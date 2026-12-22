/// <summary>큐브의 점유 상태와 한 칸 이동 규칙을 관리합니다.</summary>
public sealed class CubeBoard
{
    #region Constants and Fields

    private readonly MapObjectType[] _cells;

    #endregion

    #region Public Properties

    public int PlayerIndex { get; private set; }

    #endregion

    #region Public Methods

    /// <summary>스테이지에서 복사한 점유 배열로 플레이 상태를 초기화합니다.</summary>
    /// <param name="cells">런타임 전용 점유 배열입니다.</param>
    /// <param name="playerIndex">플레이어의 시작 칸입니다.</param>
    public CubeBoard(MapObjectType[] cells, int playerIndex)
    {
        _cells = cells;
        PlayerIndex = playerIndex;
    }

    /// <summary>공유 점유 배열을 다시 채운 뒤 플레이어의 논리 위치를 맞춥니다.</summary>
    /// <param name="start">새 배치의 시작 칸입니다.</param>
    internal void ResetPlayer(int start) => PlayerIndex = start;

    /// <summary>점유 상태를 유지하며 벽과 연속된 상자를 검사합니다.</summary>
    /// <param name="direction">출발 면 기준 진행 방향입니다.</param>
    /// <param name="plan">성공 시 보간에 사용할 이동 정보입니다.</param>
    public bool TryPlanStep(CubeEdge direction, out CubeMovePlan plan)
    {
        plan = default;
        var next = Advance(PlayerIndex, direction, out var arrival);
        var beyond = -1;
        if (_cells[next] == MapObjectType.Item)
        {
            beyond = Advance(next, arrival, out _);
            if (_cells[beyond] != MapObjectType.None) return false;
        }
        else if (_cells[next] != MapObjectType.None) return false;

        plan = new CubeMovePlan(PlayerIndex, next, beyond, arrival);
        return true;
    }

    /// <summary>보간을 마친 플레이어와 상자의 점유 위치를 함께 갱신합니다.</summary>
    /// <param name="plan">현재 보드에서 승인한 이동입니다.</param>
    internal void CommitStep(CubeMovePlan plan)
    {
        if (plan.Start != PlayerIndex || plan.Start == plan.Target)
            throw new System.InvalidOperationException("현재 위치와 이동 계획이 일치하지 않습니다.");

        if (plan.BoxTarget >= 0) _cells[plan.BoxTarget] = MapObjectType.Item;
        _cells[PlayerIndex] = MapObjectType.None;
        PlayerIndex = plan.Target;
        _cells[PlayerIndex] = MapObjectType.Player;
    }

    /// <summary>전체 배열의 칸 번호에서 소속 면을 구합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    public static FaceType FaceOf(int index) => (FaceType)(index / (StageData.FaceSize * StageData.FaceSize));

    #endregion

    #region Private Methods

    /// <summary>같은 면 또는 모서리 건너편의 다음 칸을 계산합니다.</summary>
    /// <param name="index">출발 칸입니다.</param>
    /// <param name="direction">출발 방향입니다.</param>
    /// <param name="arrival">도착 면 기준 방향입니다.</param>
    private static int Advance(int index, CubeEdge direction, out CubeEdge arrival)
    {
        var x = index % StageData.FaceSize;
        var y = index / StageData.FaceSize % StageData.FaceSize;
        arrival = direction;
        switch (direction)
        {
            case CubeEdge.North: y++; break;
            case CubeEdge.East: x++; break;
            case CubeEdge.South: y--; break;
            case CubeEdge.West: x--; break;
        }

        var face = FaceOf(index);
        if ((uint)x < StageData.FaceSize && (uint)y < StageData.FaceSize) return StageData.GetIndex(face, x, y);

        var target = CubeTopology.Cross(face, direction, (uint)x < StageData.FaceSize ? x : y);
        arrival = target.Direction;
        return StageData.GetIndex(target.Face, target.X, target.Y);
    }

    #endregion
}
