using System;
using static FaceType;
using static CubeEdge;

/// <summary>위쪽부터 시계 방향으로 나열한 면의 네 변입니다.</summary>
public enum CubeEdge
{
    North, East, South, West
}

/// <summary>정육면체의 모서리 연결과 경계 좌표 변환을 정의합니다.</summary>
public static class CubeTopology
{
    #region Constants and Fields

    // 출발 면과 변으로 도착 면, 진입 변, 변을 따른 칸 순서의 반전 여부를 조회합니다.
    private static readonly (FaceType Face, CubeEdge Entry, bool Reverse)[,] _connections =
        new (FaceType, CubeEdge, bool)[6, 4];

    #endregion

    #region Initialization

    /// <summary>전개도를 접었을 때 맞닿는 모서리 12쌍을 등록합니다.</summary>
    static CubeTopology()
    {
        Connect(Front, North, Top, South);
        Connect(Front, South, Bottom, North);
        Connect(Front, East, Right, West);
        Connect(Front, West, Left, East);
        Connect(Right, East, Back, West);
        Connect(Back, East, Left, West);
        Connect(Top, West, Left, North, true);
        Connect(Top, East, Right, North);
        Connect(Top, North, Back, North, true);
        Connect(Bottom, West, Left, South);
        Connect(Bottom, East, Right, South, true);
        Connect(Bottom, South, Back, South, true);
    }

    #endregion

    #region Public Methods

    /// <summary>면의 법선 방향으로 큐브를 관통했을 때 만나는 반대편 칸을 구합니다.</summary>
    public static int GetOppositeIndex(int index)
    {
        if ((uint)index >= StageData.CellCount) throw new ArgumentOutOfRangeException(nameof(index));
        const int size = StageData.FaceSize;
        int x = index % size, y = index / size % size;
        var face = CubeBoard.FaceOf(index);
        var opposite = face switch
        {
            Front => Back, Back => Front, Left => Right, Right => Left,
            Top => Bottom, Bottom => Top,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        // 전개도를 접으면 위아래 면의 세로축, 나머지 면의 가로축이 서로 반대입니다.
        if (face is Top or Bottom) y = size - 1 - y;
        else x = size - 1 - x;
        return StageData.GetIndex(opposite, x, y);
    }

    /// <summary>배치 툴과 실행 경고에서 공통으로 사용할 면과 로컬 좌표입니다.</summary>
    public static string CellLabel(int index) =>
        $"{CubeBoard.FaceOf(index)} ({index % StageData.FaceSize}, {index / StageData.FaceSize % StageData.FaceSize})";

    /// <summary>모서리를 넘어간 도착 칸과 그 면에서의 진행 방향을 구합니다.</summary>
    /// <param name="face">출발 면입니다.</param>
    /// <param name="edge">넘어갈 변입니다.</param>
    /// <param name="offset">가로 변은 왼쪽부터, 세로 변은 아래부터 센 위치입니다.</param>
    /// <returns>도착 면과 그 면의 열, 행, 진행 방향입니다.</returns>
    public static (FaceType Face, int X, int Y, CubeEdge Direction) Cross(
        FaceType face, CubeEdge edge, int offset)
    {
        const int last = StageData.FaceSize - 1;
        if ((uint)offset > last) throw new ArgumentOutOfRangeException(nameof(offset));

        var (destination, entry, reverse) = _connections[(int)face, (int)edge];
        var index = reverse ? last - offset : offset;
        return entry switch
        {
            North => (destination, index, last, South),
            East => (destination, last, index, West),
            South => (destination, index, 0, North),
            West => (destination, 0, index, East),
            _ => throw new InvalidOperationException()
        };
    }

    #endregion

    #region Private Methods

    /// <summary>두 변을 같은 반전 규칙으로 양방향 연결합니다.</summary>
    /// <param name="first">첫 번째 면입니다.</param>
    /// <param name="a">첫 번째 변입니다.</param>
    /// <param name="second">두 번째 면입니다.</param>
    /// <param name="b">두 번째 변입니다.</param>
    /// <param name="reverse">두 변의 좌표 순서가 반대인지 나타냅니다.</param>
    private static void Connect(FaceType first, CubeEdge a, FaceType second, CubeEdge b,
        bool reverse = false)
    {
        _connections[(int)first, (int)a] = (second, b, reverse);
        _connections[(int)second, (int)b] = (first, a, reverse);
    }

    #endregion
}
