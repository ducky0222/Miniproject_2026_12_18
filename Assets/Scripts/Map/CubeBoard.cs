/// <summary>플레이어와 NPC의 이동에 공통으로 사용하는 큐브 좌표 계산입니다.</summary>
public static class CubeBoard
{
    #region Public Methods

    /// <summary>전체 배열의 칸 번호에서 소속 면을 구합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    /// <returns>해당 칸이 속한 큐브 면입니다.</returns>
    public static FaceType FaceOf(int index) => (FaceType)(index / (StageData.FaceSize * StageData.FaceSize));

    #endregion

    #region Internal Methods

    /// <summary>같은 면 또는 모서리 건너편의 다음 칸을 계산합니다.</summary>
    /// <param name="index">출발 칸입니다.</param>
    /// <param name="direction">출발 방향입니다.</param>
    /// <param name="arrival">도착 면 기준 방향입니다.</param>
    /// <returns>면 경계를 반영한 다음 칸의 전체 맵 인덱스입니다.</returns>
    internal static int Advance(int index, CubeEdge direction, out CubeEdge arrival)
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
