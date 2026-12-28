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

    /// <summary>관찰 시작부터 복귀가 끝날 때까지 게임 이동을 잠급니다.</summary>
    public bool IsPreviewing => _state != State.Idle;
    /// <summary>실제 보드는 관찰 중 잠겨 있으므로 항상 최초 화면을 가리킵니다.</summary>
    private View Origin => new(_map.CurrentFace, _map.PlayOrientation);
    /// <summary>보행이나 다른 회전이 진행 중이면 추가 요청을 받지 않습니다.</summary>
    private bool CanRotate => isActiveAndEnabled && _map && _map.isActiveAndEnabled && _map.PlacementActive &&
        (_state == State.Previewing || (_state == State.Idle && _map.CanAcceptStep));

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

    /// <summary>회전 중이면 해당 회전을 마친 다음 가장 짧은 경로로 돌아갑니다.</summary>
    public void RestorePreview()
    {
        if (!_map || !_map.PlacementActive) return;
        if (_state == State.Rotating) _restoreRequested = true;
        if (_state != State.Previewing) return;
        _restoreRequested = false;
        if (_current.Index == Origin.Index)
        {
            _state = State.Idle;
            return;
        }
        BeginTurn(FirstStep(_current, Origin), State.Restoring);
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
        if (publish) _map.CommitView(Origin.Face, Origin.Orientation);
    }

    #endregion

    #region Private Methods

    /// <summary>최초 요청에서만 플레이 화면을 관찰 시작점으로 사용합니다.</summary>
    /// <param name="screen">화면 기준 버튼 방향입니다.</param>
    private void TryRotate(CubeEdge screen)
    {
        if (!CanRotate) return;
        if (!IsPreviewing) _current = Origin;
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

    /// <summary>현재 회전을 끝내고 예약된 복귀가 있으면 다음 회전을 시작합니다.</summary>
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
        if (restore) RestorePreview();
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
        if (!_map || !_map.PlacementActive) return;
        if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) RestorePreview();
        TickPreview(Time.deltaTime);
    }

    /// <summary>게임과 UI 입력을 처리한 후 버튼 상태를 동기화합니다.</summary>
    private void LateUpdate()
    {
        if (_startButton) _startButton.interactable = _map.isActiveAndEnabled && _map.CanStartNpc;
        bool available = CanRotate;
        foreach (var button in _rotationButtons)
            if (button) button.interactable = available;
    }

    /// <summary>비활성화 중에 맵이 관찰 상태로 잠기지 않도록 합니다.</summary>
    private void OnDisable() => CancelPreview();

    #endregion
}
