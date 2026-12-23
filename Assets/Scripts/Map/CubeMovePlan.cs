/// <summary>애니메이션이 끝날 때 한 번에 적용할 플레이어와 상자의 이동 정보입니다.</summary>
public readonly struct CubeMovePlan
{
    #region Public Properties

    /// <summary>플레이어가 출발한 칸의 전체 맵 인덱스입니다.</summary>
    public int Start { get; }
    /// <summary>플레이어의 예정 도착 칸이며 일반 밀기에서는 상자의 출발 칸입니다.</summary>
    public int Target { get; }
    /// <summary>일반 상자의 도착 칸입니다. -1이면 일반 상자 이동이 없으며 상호작용 밀기는 Pushed에서 확인합니다.</summary>
    public int BoxTarget { get; }
    /// <summary>면 경계를 지난 뒤 도착 면의 좌표계로 표현한 진행 방향입니다.</summary>
    public CubeEdge Arrival { get; }
    /// <summary>출발 면과 도착 면이 달라 회전 연출이 필요하면 true입니다.</summary>
    public bool ChangesFace => CubeBoard.FaceOf(Start) != CubeBoard.FaceOf(Target);

    #endregion

    #region Public Methods

    /// <summary>점유 상태를 바꾸지 않고 이동 경로를 기록합니다.</summary>
    /// <param name="start">플레이어의 출발 칸입니다.</param>
    /// <param name="target">도착 칸이며 밀기 전 상자의 위치이기도 합니다.</param>
    /// <param name="boxTarget">일반 상자의 도착 칸입니다. 일반 상자를 옮기지 않으면 -1입니다.</param>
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
