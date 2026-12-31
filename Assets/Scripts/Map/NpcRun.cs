using System.Collections.Generic;

/// <summary>실행 중 이동과 종료 사유를 구분합니다. 실행 객체가 없으면 배치 단계입니다.</summary>
internal enum NpcState { Moving, Trapped, Stuck, Repeated, Cleared }

/// <summary>배치 보드를 읽기 전용으로 사용하고 NPC 경로만 별도로 갱신합니다.</summary>
internal sealed class NpcRun
{
    #region Public Properties

    public int MinOverloadTick { get; set; } = 4;

    #endregion

    #region Constants and Fields

    // 칸 번호에 면 정보가 포함되므로 화면 회전과 무관하게 집계됩니다.
    private readonly Dictionary<(int, CubeEdge, CubeEdge), int> _visits = new();
    // 시작 직전의 점유와 플레이어 위치를 그대로 보존합니다.
    internal readonly InteractionBoard Board;
    // 시작 칸은 배치용 NPC 표식을 통과할 수 있도록 기억합니다.
    internal readonly int Start;
    // 마지막으로 도착한 칸과 해당 면의 진행 방향입니다.
    internal int Position;
    internal CubeEdge Direction;
    // 이동 중에는 출발 방향과 진입 방향이 서로 다를 수 있습니다.
    internal CubeEdge Exit;
    internal CubeMovePlan Step;
    // 종료하면 다음 걸음을 예약하지 않습니다.
    internal NpcState State;
    // 한 경로라도 네 번째 반복에 도달하면 이번 실행이 끝날 때까지 경고를 유지합니다.
    internal bool IsOverloaded { get; private set; }
    // 동일 칸·방향 경로를 두 번째 이상 밟으면 한 바퀴를 돈 것으로 간주합니다.
    internal bool HasCompletedLoop { get; private set; }

    #endregion

    #region Public Methods

    /// <summary>각 실행은 빈 경로 기록으로 시작합니다.</summary>
    /// <param name="board">실행이 끝날 때까지 변경하지 않을 배치입니다.</param>
    /// <param name="start">NPC 표식이 있는 칸 번호입니다.</param>
    /// <param name="direction">출발 면 기준 최초 진행 방향입니다.</param>
    internal NpcRun(InteractionBoard board, int start, CubeEdge direction)
    {
        Board = board;
        Start = Position = start;
        Direction = direction;
        Plan();
    }

    /// <summary>보간을 마친 칸에서 함정과 성공 여부를 먼저 판정합니다.</summary>
    internal void Arrive()
    {
        if (State != NpcState.Moving) return;
        Position = Step.Target;
        Direction = Step.Arrival;
        if (InteractionBoard.IsTrap(Board.Cells[Position])) State = NpcState.Trapped;
        else if (Board.Goals[Position]) State = NpcState.Cleared;
        else Plan();
    }

    #endregion

    #region Private Methods

    /// <summary>전방, 우측, 좌측 순으로 다음 한 칸을 결정하고 같은 경로의 다섯 번째 시도를 감지합니다.</summary>
    private void Plan()
    {
        for (var i = 0; i < 3; i++)
        {
            Exit = (CubeEdge)(((int)Direction + (i == 2 ? 3 : i)) & 3);
            var target = CubeBoard.Advance(Position, Exit, out var arrival);
            var piece = Board.Cells[target];
            if (target != Start && piece != InteractionPiece.Empty &&
                !InteractionBoard.IsItem(piece) && !InteractionBoard.IsTrap(piece)) continue;
            var key = (Position, Direction, Exit);
            _visits.TryGetValue(key, out var count);
            _visits[key] = count + 1;
            if (count + 1 >= 2) HasCompletedLoop = true;
            if (count + 1 >= MinOverloadTick) IsOverloaded = true;
            if (count + 1 >= MinOverloadTick + 1) State = NpcState.Repeated;
            Step = new CubeMovePlan(Position, target, arrival);
            return;
        }
        State = NpcState.Stuck;
    }

    #endregion
}
