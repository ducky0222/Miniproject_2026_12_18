/// <summary>플레이어와 NPC가 한 걸음 이동할 때의 경로와 면 전환 정보입니다.</summary>
public readonly struct CubeMovePlan
{
    #region Public Properties

    /// <summary>이동을 시작한 칸의 전체 맵 인덱스입니다.</summary>
    public int Start { get; }
    /// <summary>한 걸음의 예정 도착 칸입니다.</summary>
    public int Target { get; }
    /// <summary>면 경계를 지난 뒤 도착 면의 좌표계로 표현한 진행 방향입니다.</summary>
    public CubeEdge Arrival { get; }
    /// <summary>출발 면과 도착 면이 달라 회전 연출이 필요하면 true입니다.</summary>
    public bool ChangesFace => CubeBoard.FaceOf(Start) != CubeBoard.FaceOf(Target);

    #endregion

    #region Public Methods

    /// <summary>점유 상태를 바꾸지 않고 이동 경로를 기록합니다.</summary>
    /// <param name="start">이동을 시작할 칸입니다.</param>
    /// <param name="target">도착 칸이며 밀기 전 상자의 위치이기도 합니다.</param>
    /// <param name="arrival">도착 면 기준 진행 방향입니다.</param>
    internal CubeMovePlan(int start, int target, CubeEdge arrival)
    {
        Start = start;
        Target = target;
        Arrival = arrival;
    }

    #endregion
}
