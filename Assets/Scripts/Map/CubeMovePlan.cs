/// <summary>애니메이션이 끝날 때 한 번에 적용할 플레이어와 상자의 이동 정보입니다.</summary>
public readonly struct CubeMovePlan
{
    #region Public Properties

    public int Start { get; }
    public int Target { get; }
    public int BoxTarget { get; }
    public CubeEdge Arrival { get; }
    public bool ChangesFace => CubeBoard.FaceOf(Start) != CubeBoard.FaceOf(Target);

    #endregion

    #region Public Methods

    /// <summary>점유 상태를 바꾸지 않고 이동 경로를 기록합니다.</summary>
    /// <param name="start">플레이어의 출발 칸입니다.</param>
    /// <param name="target">도착 칸이며 밀기 전 상자의 위치이기도 합니다.</param>
    /// <param name="boxTarget">상자의 도착 칸입니다. 밀지 않으면 -1입니다.</param>
    /// <param name="arrival">도착 면 기준 진행 방향입니다.</param>
    internal CubeMovePlan(int start, int target, int boxTarget, CubeEdge arrival)
    {
        Start = start;
        Target = target;
        BoxTarget = boxTarget;
        Arrival = arrival;
    }

    #endregion
}
