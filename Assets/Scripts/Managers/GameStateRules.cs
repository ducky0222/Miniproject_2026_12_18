using static GameState;
using static GameAction;

/// <summary>맵과 UI에서 공유할 SYS-06 단계별 조작 권한과 전환 목적지를 결정합니다.</summary>
public static class GameStateRules
{
    #region Public Methods

    /// <summary>현재 단계가 조작을 허용하는지 판정합니다. 이동 중 잠금과 행동 기록은 호출 측에서 별도로 확인합니다.</summary>
    /// <param name="state">판정할 진행 단계입니다.</param>
    /// <param name="action">사용하려는 기능이나 전환 사유입니다.</param>
    /// <param name="conditionMet">시작 준비 또는 조건부 힌트·설정 접근 조건을 확인한 경우에만 참입니다.</param>
    /// <returns>단계와 해당 기능의 조건을 만족하면 참입니다.</returns>
    public static bool Can(GameState state, GameAction action, bool conditionMet = false) => action switch
    {
        MovePlayer => state is Placement or Observing,
        Manipulate or Undo => state == Placement,
        MoveNpc => state == NpcRunning,
        Rotate => state is Placement or NpcRunning or Observing,
        Hint => state is Placement or NpcRunning or Observing || (state == PlacementPaused && conditionMet),
        Settings => state is PlacementPaused or Observing || (conditionMet && state is Placement or NpcRunning),
        _ => Destination(state, action, conditionMet).HasValue
    };

    #endregion

    #region Internal Methods

    /// <summary>진행 단계 변경을 수반하는 요청만 처리합니다. 재시작은 실행 직전, 초기화는 최초 배치 기준입니다.</summary>
    /// <param name="state">요청 전 단계입니다.</param>
    /// <param name="action">요청하거나 완료한 작업입니다.</param>
    /// <param name="conditionMet">NPC 출발 전 이동과 연쇄 처리가 끝나고 출발 준비가 됐는지 나타냅니다.</param>
    /// <returns>허용된 목적지이며 전환할 수 없으면 null입니다.</returns>
    internal static GameState? Destination(GameState state, GameAction action, bool conditionMet) =>
        (state, action) switch
        {
            (Initializing, Ready) => Placement,
            (Placement, StartNpc) when conditionMet => NpcRunning,
            (Placement, Pause) => PlacementPaused,
            (PlacementPaused, Resume) => Placement,
            (NpcRunning, Pause) => Observing,
            (Observing, Resume) => NpcRunning,
            (NpcRunning or Observing, Restart) => Placement,
            (Placement or PlacementPaused or NpcRunning or Observing, ResetStage) => Placement,
            (NpcRunning, Fail) => Failure,
            (Failure, Recovered) => Placement,
            (NpcRunning, Clear) => Cleared,
            (Cleared, Retry) => Placement,
            _ => null
        };

    #endregion
}
