using System;
using System.Collections.Generic;

/// <summary>인게임 화면에 배치 정보와 행동 취소, 팝업 입력 잠금을 제공합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // Plan이 다음 보드를 복사해서 만들므로 확정된 이전 보드를 그대로 보관할 수 있습니다.
    private readonly Stack<(InteractionBoard Board, CubeOrientation Orientation)> _history = new();
    // 면 회전 완료 시점에는 이미 화면 방향이 바뀌므로 이동 전에 저장합니다.
    private CubeOrientation _stepOrientation;
    // 팝업이 입력을 점유하는 동안 NPC 힌트만 자동 이동을 계속 허용합니다.
    private bool _dialogOpen;
    // 이미 일시정지한 애니메이터를 팝업을 닫을 때 잘못 재개하지 않도록 구분합니다.
    private bool _freezeDialog;

    #endregion

    #region Properties

    /// <summary>현재 맵의 상태를 소유하는 매니저입니다.</summary>
    internal GameStateManager Manager => _manager;

    /// <summary>스테이지 또는 예제 교체가 완료되면 표시 정보를 갱신하도록 알립니다.</summary>
    internal event Action BoardLoaded;
    /// <summary>유효한 뒤로가기(Undo)가 1회 실행 완료되었을 때 알립니다.</summary>
    internal event Action StepUndone;

    /// <summary>테스트 예제를 제외한 현재 스테이지입니다. 예제에서는 null입니다.</summary>
    internal StageData CurrentStage => _testMode is TestMode.NpcExample or TestMode.InteractionExample ? null : _stage;

    /// <summary>현재 스테이지 파일의 번호 또는 테스트 예제의 번호와 이름입니다.</summary>
    internal string BoardTitle => _testMode switch
    {
        TestMode.NpcExample => $"NPC {_npcExample + 1:00} · {NpcExamples.Names[_npcExample]}",
        TestMode.InteractionExample => $"상호작용 {_example + 1:00}",
        _ when _stage && int.TryParse(_stage.name.Split('.')[0], out int number) => $"STAGE-{number:00}",
        _ => _stage ? _stage.StageName : "스테이지 준비 중"
    };

    /// <summary>다른 면 정지 확인 중에는 직전 행동 취소로 플레이어 면에 복귀하되 화면 전환·NPC 등장 중에는 차단합니다.</summary>
    public bool CanUndo => _history.Count > 0 && PlacementActive && _manager.Can(GameAction.Undo)
        && _pending == null && !_player.IsTurning && _run == null
        && (!_viewTransitioning || IsInteractionPlaying) && !IsNpcRestarting && (!_preview || !_preview.IsRotating);

    /// <summary>뒤로가기 버튼 외형을 활성 색으로 유지할지 나타냅니다. 이력이 있으면 이동·회전·일시정지·팝업 중에도 색을 유지합니다.</summary>
    internal bool CanDisplayUndo
    {
        get
        {
            if (_history.Count == 0 || _run != null) return false;
            if (!_manager) return true;
            return _manager.CurrentState is GameState.Placement or GameState.PlacementPaused;
        }
    }

    #endregion

    #region Public Methods

    /// <summary>마지막으로 완료한 한 걸음과 그로 인한 밀기, 연쇄 반응을 함께 취소합니다.</summary>
    public void UndoStep()
    {
        if (!CanUndo) return;
        var previous = _history.Pop();
        RestorePlacement(previous.Board, previous.Orientation);
        StepUndone?.Invoke();
    }

    /// <summary>팝업에 입력을 넘기되 NPC 이동 중 힌트는 진행을 멈추지 않습니다.</summary>
    /// <param name="confirmReset">초기화 확인창이면 참이고 힌트면 거짓입니다.</param>
    internal void BeginDialog(bool confirmReset)
    {
        CompleteInteraction();
        _dialogOpen = true;
        _freezeDialog = _manager.CurrentState == GameState.Placement ||
            (confirmReset && _manager.CurrentState == GameState.NpcRunning);
        if (_freezeDialog) FreezeActors();
    }

    /// <summary>팝업이 정지시킨 애니메이션만 재개하고 원래 진행 단계의 입력을 허용합니다.</summary>
    internal void EndDialog()
    {
        if (_freezeDialog) ReleasePause();
        _dialogOpen = _freezeDialog = false;
    }

    #endregion
}
