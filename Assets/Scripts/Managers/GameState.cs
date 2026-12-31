/// <summary>인게임 한 세션의 진행 단계입니다. 맵 준비 전에는 조작을 차단합니다.</summary>
public enum GameState
{
    Initializing,
    Placement,
    PlacementPaused,
    NpcRunning,
    Observing,
    Failure,
    Cleared
}

/// <summary>공통 권한을 조회할 조작과, 맵에서 발생한 진행 단계 변경 사유입니다.</summary>
public enum GameAction
{
    MovePlayer, Manipulate, Undo, MoveNpc, StartNpc, Pause, Resume,
    Rotate, Restart, ResetStage, Hint, Settings,
    Ready, Fail, Recovered, Clear, Retry
}
