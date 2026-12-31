using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>게임 보드를 이동시키지 않고 다른 면을 관찰한 뒤 플레이 화면으로 돌아갑니다.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayableCubemap), typeof(CubeTransition))]
public sealed class CubePreviewController : MonoBehaviour
{
    #region Constants and Fields

    // 회전 애니메이션과 입력을 동시에 실행하지 않도록 구분합니다.
    private enum State { Idle, Rotating, Previewing, Restoring }

    // 실제 시작 가능 조건을 인게임 버튼에 반영합니다.
    [Tooltip("인게임 NPC 시작 버튼을 지정하세요.")]
    [SerializeField] private Button _startButton;
    // 네 버튼의 클릭 방향은 각 OnClick에서 지정합니다.
    [Tooltip("상하좌우 관찰 버튼을 연결하세요.")]
    [SerializeField] private Button[] _rotationButtons = new Button[4];

    // 플레이 위치와 입력 가능 여부를 제공하는 맵입니다.
    private PlayableCubemap _map;
    // 보행과 공유하는 면 전환 연출입니다.
    private CubeTransition _transition;
    // 현재 입력을 허용할지 결정하는 관찰 단계입니다.
    private State _state;
    // 회전을 마친 화면과 이번 회전의 목적 화면입니다.
    private View _current, _next;
    // 한 번의 회전에 사용한 시간입니다.
    private float _elapsed;
    // 회전 중 받은 복귀 요청을 완료 시점까지 유지합니다.
    private bool _restoreRequested;

    /// <summary>면과 화면 방향을 함께 식별하여 같은 면의 다른 방향을 구분합니다.</summary>
    internal readonly struct View
    {
        /// <summary>정면에 나타나는 면입니다.</summary>
        internal FaceType Face { get; }
        /// <summary>화면에서 면이 돌아간 방향입니다.</summary>
        internal CubeOrientation Orientation { get; }
        /// <summary>여섯 면과 네 방향을 조합한 탐색 번호입니다.</summary>
        internal int Index => (int)Face * 4 + Orientation.QuarterTurns;

        /// <summary>한 화면을 구성합니다.</summary>
        /// <param name="face">표시할 면입니다.</param>
        /// <param name="orientation">면의 화면 방향입니다.</param>
        internal View(FaceType face, CubeOrientation orientation)
        {
            Face = face;
            Orientation = orientation;
        }

        /// <summary>버튼 방향으로 한 번 회전한 뒤의 화면을 계산합니다.</summary>
        /// <param name="screen">화면 기준 방향입니다.</param>
        /// <returns>인접 면과 연결된 모서리에 맞춘 화면 방향입니다.</returns>
        internal View Step(CubeEdge screen)
        {
            var edge = CubeTopology.Cross(Face, Orientation.ToLocalDirection(screen), StageData.FaceSize / 2);
            return new View(edge.Face, CubeOrientation.Align(screen, edge.Direction));
        }
    }

    #endregion

    #region Public Properties

    /// <summary>관찰 시작부터 복귀가 끝날 때까지 수동 화면 확인 상태인지 나타냅니다.</summary>
    public bool IsPreviewing => _state != State.Idle;

    /// <summary>회전 도중 예약한 복귀를 포함해 플레이어 시점으로 돌아가는 중인지 알립니다.</summary>
    internal bool IsReturning => _restoreRequested || _state == State.Restoring;
    /// <summary>화면 회전 애니메이션이 진행 중이면 true입니다.</summary>
    internal bool IsRotating => _state is State.Rotating or State.Restoring;
    /// <summary>Space 키 입력 시 복귀할 플레이어 기준 화면입니다.</summary>
    private View ReturnTarget => _map.PlayerReturnView;
    /// <summary>보행이나 다른 회전이 진행 중이면 추가 요청을 받지 않습니다.</summary>
    private bool CanRotate => isActiveAndEnabled && _map && _map.isActiveAndEnabled &&
        _map.CanRotateView && (_state is State.Idle or State.Previewing);

    #endregion

    #region Public Methods

    /// <summary>위쪽 버튼에서 호출합니다.</summary>
    public void RotateUp() => TryRotate(CubeEdge.North);
    /// <summary>오른쪽 버튼에서 호출합니다.</summary>
    public void RotateRight() => TryRotate(CubeEdge.East);
    /// <summary>아래쪽 버튼에서 호출합니다.</summary>
    public void RotateDown() => TryRotate(CubeEdge.South);
    /// <summary>왼쪽 버튼에서 호출합니다.</summary>
    public void RotateLeft() => TryRotate(CubeEdge.West);

    /// <summary>현재 단계와 무관하게 플레이어 위치의 면으로 최단 경로 복귀합니다.</summary>
    public void RestorePreview()
    {
        if (!_map || !_map.CanTickPreview) return;
        if (_state == State.Rotating)
        {
            _restoreRequested = true;
            return;
        }
        if (_state == State.Restoring) return;
        if (_state == State.Idle && !_map.CanRotateView) return;

        var goal = ReturnTarget;
        var current = _state == State.Idle ? _map.CurrentBaseView : _current;
        _restoreRequested = false;

        // 이미 플레이어 위치 면을 보고 있으면 추가 전환을 실행하지 않습니다.
        if (_map.IsNpcRunning)
        {
            if (current.Face == goal.Face)
            {
                if (_state == State.Previewing && _map.TryResumeNpcTracking(current.Face, current.Orientation))
                    _state = State.Idle;
                return;
            }
        }
        else if (current.Index == goal.Index)
        {
            _state = State.Idle;
            return;
        }

        if (_state == State.Idle) _current = current;
        BeginTurn(FirstStep(_current, goal), State.Restoring);
    }

    /// <summary>NPC가 현재 수동 표시 면에 진입했을 때 화면을 유지한 채 자동 추적으로 인계합니다.</summary>
    internal void AdoptCurrentView()
    {
        _state = State.Idle;
        _restoreRequested = false;
    }

    /// <summary>화면 기준 방향(상·우·하·좌)에 해당하는 회전 버튼을 반환합니다.</summary>
    /// <param name="screen">찾을 화면 기준 방향입니다.</param>
    /// <returns>해당 방향의 회전 버튼이며 연결되지 않았으면 null입니다.</returns>
    internal Button GetRotationButton(CubeEdge screen)
    {
        if (_rotationButtons == null) return null;
        foreach (var button in _rotationButtons)
        {
            if (!button) continue;
            var pos = button.GetComponent<RectTransform>().anchoredPosition;
            var edge = Mathf.Abs(pos.x) >= Mathf.Abs(pos.y)
                ? (pos.x >= 0f ? CubeEdge.East : CubeEdge.West)
                : (pos.y >= 0f ? CubeEdge.North : CubeEdge.South);
            if (edge == screen) return button;
        }
        return null;
    }

    /// <summary>스테이지 재배치나 컴포넌트 비활성화 전에 연출을 정리합니다.</summary>
    /// <param name="publish">곧바로 보드를 다시 배치하는 경우 중간 화면 알림을 생략합니다.</param>
    internal void CancelPreview(bool publish = true)
    {
        if (!IsPreviewing) return;
        if (_transition && _state != State.Previewing) _transition.Complete();
        _state = State.Idle;
        _restoreRequested = false;
        if (!_map) return;
        _map.RestorePlayView();
        var baseView = _map.CurrentBaseView;
        if (publish) _map.CommitView(baseView.Face, baseView.Orientation);
    }

    #endregion

    #region Private Methods

    /// <summary>최초 요청에서만 현재 추적 화면을 수동 전환 시작점으로 사용합니다.</summary>
    /// <param name="screen">화면 기준 버튼 방향입니다.</param>
    private void TryRotate(CubeEdge screen)
    {
        if (!CanRotate) return;
        _map.CompleteInteraction();
        if (!IsPreviewing) _current = _map.CurrentBaseView;
        BeginTurn(screen, State.Rotating);
    }

    /// <summary>한 면을 회전하는 동안 다른 요청이 연출을 덮어쓰지 않도록 합니다.</summary>
    /// <param name="screen">화면 기준 회전 방향입니다.</param>
    /// <param name="state">직접 회전 또는 복귀 단계입니다.</param>
    private void BeginTurn(CubeEdge screen, State state)
    {
        _state = state;
        _elapsed = 0f;
        _next = _current.Step(screen);
        _map.PreparePreview(_current.Face, _next.Face, _next.Orientation, screen);
    }

    /// <summary>최대 24개 화면을 너비 우선으로 탐색합니다.</summary>
    /// <param name="start">현재 관찰 화면입니다.</param>
    /// <param name="goal">현재와 다른 복귀 화면입니다.</param>
    /// <returns>최단 경로에서 처음 눌러야 할 방향입니다.</returns>
    internal static CubeEdge FirstStep(View start, View goal)
    {
        System.Span<View> queue = stackalloc View[24];
        System.Span<CubeEdge> first = stackalloc CubeEdge[24];
        int visited = 1 << start.Index;
        queue[0] = start;
        int count = 1;
        for (int i = 0; i < count; i++)
        {
            for (int d = 0; d < 4; d++)
            {
                var next = queue[i].Step((CubeEdge)d);
                int bit = 1 << next.Index;
                if ((visited & bit) != 0) continue;
                visited |= bit;
                first[count] = i == 0 ? (CubeEdge)d : first[i];
                if (next.Index == goal.Index) return first[count];
                queue[count++] = next;
            }
        }
        throw new System.InvalidOperationException("복귀할 큐브 화면에 도달할 수 없습니다.");
    }

    /// <summary>현재 회전을 끝내고 예약된 복귀나 NPC 자동 추적 재개를 처리합니다.</summary>
    /// <param name="delta">이번 프레임에 흐른 게임 시간(초)입니다.</param>
    internal void TickPreview(float delta)
    {
        if (_state != State.Rotating && _state != State.Restoring) return;
        _elapsed += delta;
        _transition.RotateFaces(Mathf.Clamp01(_elapsed / _transition.Duration));
        if (_elapsed < _transition.Duration) return;
        _transition.Complete();
        _current = _next;
        _map.DisplayPreview(_current.Face, _current.Orientation);
        bool restore = _state == State.Restoring || _restoreRequested;
        _state = State.Previewing;
        if (restore)
        {
            RestorePreview();
        }
        else if (_map.IsNpcRunning)
        {
            if (_map.TryResumeNpcTracking(_current.Face, _current.Orientation))
                _state = State.Idle;
        }
        else if (_current.Face == ReturnTarget.Face)
        {
            _map.AdoptPlayerView(_current.Orientation);
            _state = State.Idle;
        }
        if (_state is State.Idle or State.Previewing)
            _map.CommitView(_current.Face, _current.Orientation);
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>같은 오브젝트에서 맵과 공통 연출을 찾습니다.</summary>
    private void Awake()
    {
        _map = GetComponent<PlayableCubemap>();
        _transition = GetComponent<CubeTransition>();
    }

    /// <summary>테스트 모드와 관계없이 Space와 회전 시간을 처리합니다.</summary>
    private void Update()
    {
        if (!_map || !_map.CanTickPreview) return;
        if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) RestorePreview();
        TickPreview(Time.deltaTime);
    }

    /// <summary>게임과 UI 입력을 처리한 후 버튼 외형을 동기화합니다. 짧은 동작 잠금 중에는 색상을 유지합니다.</summary>
    private void LateUpdate()
    {
        if (_startButton) _startButton.interactable = _map.isActiveAndEnabled && _map.CanDisplayStartNpc;
        bool available = isActiveAndEnabled && _map && _map.isActiveAndEnabled && _map.CanDisplayRotateView;
        foreach (var button in _rotationButtons)
            if (button) button.interactable = available;
    }

    /// <summary>비활성화 중에 맵이 관찰 상태로 잠기지 않도록 합니다.</summary>
    private void OnDisable() => CancelPreview();

    #endregion
}
