using static StageData;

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

    /// <summary>목적지를 모두 검사한 후 플레이어와 상자의 이동을 함께 확정합니다.</summary>
    /// <param name="direction">출발 면에서의 이동 방향입니다.</param>
    /// <param name="arrival">플레이어가 진입한 면에서의 진행 방향입니다.</param>
    /// <param name="boxTarget">상자의 도착 칸이며 밀지 않으면 -1입니다.</param>
    public bool TryStep(CubeEdge direction, out CubeEdge arrival, out int boxTarget)
    {
        boxTarget = -1;
        int next = Advance(PlayerIndex, direction, out arrival);
        if (_cells[next] == MapObjectType.Pushable)
        {
            int beyond = Advance(next, arrival, out _);
            if (_cells[beyond] != MapObjectType.None) return false;
            boxTarget = beyond;
            _cells[beyond] = MapObjectType.Pushable;
        }
        else if (_cells[next] != MapObjectType.None) return false;

        _cells[PlayerIndex] = MapObjectType.None;
        _cells[next] = MapObjectType.Player;
        PlayerIndex = next;
        return true;
    }

    /// <summary>전체 배열의 칸 번호에서 소속 면을 구합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    public static FaceType FaceOf(int index) => (FaceType)(index / (FaceSize * FaceSize));

    #endregion

    #region Private Methods

    /// <summary>같은 면 또는 모서리 건너편의 다음 칸을 계산합니다.</summary>
    /// <param name="index">출발 칸입니다.</param>
    /// <param name="direction">출발 방향입니다.</param>
    /// <param name="arrival">도착 면 기준 방향입니다.</param>
    private static int Advance(int index, CubeEdge direction, out CubeEdge arrival)
    {
        int x = index % FaceSize;
        int y = index / FaceSize % FaceSize;
        arrival = direction;
        switch (direction)
        {
            case CubeEdge.North: y++; break;
            case CubeEdge.East: x++; break;
            case CubeEdge.South: y--; break;
            case CubeEdge.West: x--; break;
        }

        FaceType face = FaceOf(index);
        if ((uint)x < FaceSize && (uint)y < FaceSize) return GetIndex(face, x, y);

        var target = CubeTopology.Cross(face, direction, (uint)x < FaceSize ? x : y);
        arrival = target.Direction;
        return GetIndex(target.Face, target.X, target.Y);
    }

    #endregion
}
