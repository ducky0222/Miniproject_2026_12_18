using System.Collections.Generic;
using UnityEngine;

/// <summary>씬에서 지정한 매니저와 맵의 진행을 연결합니다. 별도 검증용 맵은 독립적으로 실행합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // 인게임 맵만 연결해 테스트용으로 생성한 맵이 같은 진행 상태를 변경하지 않게 합니다.
    [Tooltip("이 맵을 담당하는 씬의 GameStateManager입니다. 독립 검증용 맵은 비워 둡니다.")]
    [SerializeField] private GameStateManager _manager;

    // 모서리 보행 등에서 이미 조절된 속도를 재개할 때 그대로 돌려놓습니다.
    private readonly Dictionary<Animator, float> _pausedSpeeds = new();
    // 관찰자 이동과 분리해 둔 NPC 카메라의 면과 방향입니다.
    private FaceType _npcFace;
    private CubeOrientation _npcOrientation;
    // 재진입할 때도 이전 관찰 화면의 방향을 유지합니다.
    private CubeOrientation _observerOrientation;
    // 회전 구간 밖에서는 -1입니다.
    private float _pausedRotation = -1f;
    // 관찰 중 다른 면을 회전해 보아도 정지 시점의 NPC 로컬 위치를 보존합니다.
    private Vector3 _pausedNpcLocal;
    // 관찰 중 다른 면에서는 NPC만 숨기고 이동 데이터와 애니메이션은 유지합니다.
    private SpriteRenderer _pausedNpc;
    // 전체 화면 일시정지 팝업이 열려 있는 동안 뒤쪽 관찰 이동과 수동 회전을 차단합니다.
    private bool _pauseMenuOpen;

    #endregion

    #region Properties

    /// <summary>배치 단계에서만 일반 플레이어 걸음과 미리보기 시간을 진행합니다.</summary>
    internal bool PlacementActive => !_dialogOpen && (!_manager || (!_manager.IsNotifying && _manager.Can(GameAction.Manipulate)));

    /// <summary>첫 입장과 성공 후 다시하기는 일반 초기화와 다른 전환을 사용합니다.</summary>
    private GameAction BoardLoadAction => _manager.CurrentState switch
    {
        GameState.Initializing => GameAction.Ready,
        GameState.Cleared => GameAction.Retry,
        _ => GameAction.ResetStage
    };

    /// <summary>실패 연출과 상태 이벤트 전달 중에는 테스트 입력도 보드를 바꿀 수 없습니다.</summary>
    internal bool CanLoadBoard => !_dialogOpen && (!_manager || (!_manager.IsNotifying && _manager.Can(BoardLoadAction)));

    #endregion

    #region Public Methods

    /// <summary>배치 중에는 현재 동작을 동결하고 NPC 실행 중에는 관찰자 화면으로 전환합니다.</summary>
    public void RequestPause()
    {
        if (_dialogOpen || !_manager || _manager.IsNotifying || !_manager.Can(GameAction.Pause)) return;
        CompleteInteraction();
        FreezeActors();

        if (_run != null)
        {
            bool wasManualView = _preview && _preview.IsPreviewing;
            if (wasManualView) _preview.CancelPreview(publish: false);
            _npcFace = CurrentFace;
            _npcOrientation = _orientation;
            _pausedNpc = _objects[_npcStart].Renderer;
            float elapsed = _npcTime - Mathf.Max(0.05f, _npcSeconds) * 0.5f;
            if (!wasManualView && _run.Step.ChangesFace && elapsed >= 0f && elapsed < _transition.Duration)
            {
                _pausedRotation = elapsed / _transition.Duration;
                _transition.FlattenFaces();
            }
            else
            {
                var npcRoot = _faces[(int)_npcFace];
                npcRoot.localRotation = Quaternion.AngleAxis(-90f * _npcOrientation.QuarterTurns, Vector3.forward);
                if (wasManualView) PositionActorOnFace(npcRoot);
                _pausedNpcLocal = npcRoot.InverseTransformPoint(_actor.transform.position);
            }
            // SYS-02/06: 관찰 모드에 처음 진입할 때부터 반투명 외형을 적용합니다.
            _observer.color = _playerColor * new Color(1f, 1f, 1f, _observerAlpha);
            ShowObserverFace(CubeBoard.FaceOf(_observerIndex), _observerOrientation);
            _observer.enabled = true;
            if (_trapFeedback)
                _trapFeedback.SuppressImmediate(_faces[(int)CurrentFace].TransformPoint(LocalPosition(_observerIndex)));
            else
                DisplayObserver();
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
        }
        _manager.TryTransition(GameAction.Pause);
        if (_run != null) CommitView(CurrentFace, _orientation);
    }

    /// <summary>관찰 종료 시 NPC 화면을 먼저 복원하고 중단한 시점부터 진행합니다.</summary>
    public void RequestResume()
    {
        if (_dialogOpen || !_manager || _manager.IsNotifying || !_manager.Can(GameAction.Resume)) return;
        if (_run != null)
        {
            if (_preview && _preview.IsPreviewing) _preview.CancelPreview(publish: false);
            _observerOrientation = _orientation;
            Focus(_npcFace, _npcOrientation);
            if (_pausedRotation >= 0f)
            {
                BeginViewTransition();
                _observer.enabled = false;
                _actor.Display(_transition.Rotate(_pausedRotation));
            }
            else
            {
                _actor.Display(_faces[(int)_npcFace].TransformPoint(_pausedNpcLocal));
                DisplayObserver();
            }
        }
        ReleasePause();
        _manager.TryTransition(GameAction.Resume);
        if (_run != null && !_viewTransitioning) CommitView(CurrentFace, _orientation);
    }

    /// <summary>단일 테스트 버튼과 단축키에서 현재 단계에 맞는 요청을 선택합니다.</summary>
    public void TogglePause()
    {
        if (_manager && _manager.Can(GameAction.Resume)) RequestResume();
        else RequestPause();
    }

    /// <summary>일시정지 팝업 열림 여부를 반영해 뒤쪽 관찰 이동과 화면 회전 입력을 제어합니다.</summary>
    /// <param name="open">일시정지 팝업이 화면에 열려 있으면 true입니다.</param>
    internal void SetPauseMenuOpen(bool open) => _pauseMenuOpen = open;

    #endregion

    #region Private Methods

    /// <summary>현재 걸음의 보간과 애니메이션 재생 속도를 일시정지에 맞춥니다.</summary>
    private void FreezeActors()
    {
        if (_trapFeedback) _trapFeedback.SetPaused(true);
        if (_waterReflection) _waterReflection.SetPaused(true);
        Freeze(_player.GetComponent<Animator>());
        foreach (var item in _objects)
            if (item && item.TryGetComponent<Animator>(out var animator)) Freeze(animator);
        foreach (var goal in _goals)
            if (goal && goal.TryGetComponent<Animator>(out var animator)) Freeze(animator);
    }

    /// <summary>전체 게임 시간에 영향을 주지 않고 해당 애니메이터만 정지합니다.</summary>
    /// <param name="animator">정지할 대상이며 애니메이터가 없는 테스트 오브젝트는 건너뜁니다.</param>
    private void Freeze(Animator animator)
    {
        if (animator && _pausedSpeeds.TryAdd(animator, animator.speed)) animator.speed = 0f;
    }

    /// <summary>재개하거나 보드의 오브젝트를 풀로 돌려보내기 전에 표시 상태를 복원합니다.</summary>
    private void ReleasePause()
    {
        if (_trapFeedback) _trapFeedback.SetPaused(false);
        if (_waterReflection) _waterReflection.SetPaused(false);
        foreach (var pair in _pausedSpeeds)
            if (pair.Key) pair.Key.speed = pair.Value;
        _pausedSpeeds.Clear();
        if (_pausedNpc) _pausedNpc.enabled = true;
        _pausedNpc = null;
        _pausedRotation = -1f;
    }

    /// <summary>NPC의 이동 데이터는 유지하고 관찰자가 바라보는 면만 표시합니다.</summary>
    /// <param name="face">관찰자 위치에 해당하는 면입니다.</param>
    /// <param name="orientation">관찰자 기준의 화면 방향입니다.</param>
    private void ShowObserverFace(FaceType face, CubeOrientation orientation)
    {
        Focus(face, orientation);
        _pausedNpc.enabled = face == _npcFace && _pausedRotation < 0f;
    }

    #endregion
}
