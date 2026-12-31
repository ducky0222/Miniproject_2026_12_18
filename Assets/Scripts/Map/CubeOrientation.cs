/// <summary>현재 면이 화면에서 시계 방향으로 회전한 횟수를 관리합니다.</summary>
public readonly struct CubeOrientation
{
    #region Public Properties

    /// <summary>화면에서 면이 시계 방향으로 회전한 90도 단위 횟수입니다(0</summary>
    /// <param name="3).">3).</param>
    public int QuarterTurns { get; }

    #endregion

    #region Public Methods

    /// <summary>90도 단위 회전을 한 바퀴 이내로 정규화합니다.</summary>
    /// <param name="turns">시계 방향으로 회전한 횟수입니다.</param>
    public CubeOrientation(int turns) => QuarterTurns = turns & 3;

    /// <summary>화면 입력에 해당하는 원본 면의 진행 방향을 구합니다.</summary>
    /// <param name="screen">화면 기준 방향입니다.</param>
    /// <returns>현재 면의 회전을 보정한 로컬 진행 방향입니다.</returns>
    // % 4또한 4개의 상태를 나타낼 때 유용하지만, 여기서는 음수가 나올 수 있으므로 더 보편적인 상황을 위해 & 3을 적용한다.
    public CubeEdge ToLocalDirection(CubeEdge screen) => (CubeEdge)(((int)screen - QuarterTurns) & 3);  

    /// <summary>진입 후에도 같은 화면 방향을 향하는 도착 면의 회전을 구합니다.</summary>
    /// <param name="screen">플레이어가 누른 화면 방향입니다.</param>
    /// <param name="arrival">모서리를 건넌 뒤의 논리 방향입니다.</param>
    /// <returns>진입 후에도 화면상 진행 방향을 유지하는 면 방향입니다.</returns>
    public static CubeOrientation Align(CubeEdge screen, CubeEdge arrival) =>
        new((int)screen - (int)arrival);

    #endregion
}
