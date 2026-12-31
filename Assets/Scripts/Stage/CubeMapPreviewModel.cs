/// <summary>스테이지 선택 화면의 읽기 전용 6면 맵 미리보기 상태와 회전 좌표 변환을 계산합니다.</summary>
public sealed class CubeMapPreviewModel
{
    #region Public Properties

    /// <summary>현재 미리보기 중인 스테이지 원본이며 미설정 시 null입니다.</summary>
    public StageData CurrentStage { get; private set; }
    /// <summary>현재 화면에 표시 중인 큐브 면입니다.</summary>
    public FaceType CurrentFace { get; private set; } = FaceType.Front;
    /// <summary>현재 표시 면의 시계 방향 90도 회전 상태입니다.</summary>
    public CubeOrientation Orientation { get; private set; }
    /// <summary>현재 면의 영문 단일 기호(F/B/L/R/U/D)입니다.</summary>
    public string FaceCode => GetFaceCode(CurrentFace);
    /// <summary>현재 면을 기호와 한글로 함께 표기한 문자열입니다.</summary>
    public string FaceDisplayLabel => FormatFaceLabel(CurrentFace);

    #endregion

    #region Public Methods

    /// <summary>새 스테이지를 불러와 플레이어 시작 면과 기본 방향으로 초기화합니다.</summary>
    /// <param name="stage">미리보기에 표시할 스테이지 원본입니다. null이면 기본 면으로 비웁니다.</param>
    public void SetStage(StageData stage)
    {
        CurrentStage = stage;
        Orientation = default;
        CurrentFace = FindPlayerFace(stage);
    }

    /// <summary>화면 기준 지정 방향으로 인접 면으로 한 번 전환합니다.</summary>
    /// <param name="screenDirection">이동할 인접 면의 화면 방향입니다.</param>
    /// <returns>유효한 스테이지가 있어 면을 전환했으면 true입니다.</returns>
    public bool Step(CubeEdge screenDirection)
    {
        if (!CurrentStage) return false;
        var localEdge = Orientation.ToLocalDirection(screenDirection);
        var crossed = CubeTopology.Cross(CurrentFace, localEdge, StageData.FaceSize / 2);
        CurrentFace = crossed.Face;
        Orientation = CubeOrientation.Align(screenDirection, crossed.Direction);
        return true;
    }

    /// <summary>현재 화면 회전이 반영된 격자 좌표의 초기 칸 점유 데이터를 반환합니다.</summary>
    /// <param name="screenX">화면 기준 왼쪽부터 0~4 열 번호입니다.</param>
    /// <param name="screenY">화면 기준 아래부터 0~4 행 번호입니다.</param>
    /// <returns>해당 화면 위치에 그려야 할 스테이지 칸 데이터이며 유효하지 않으면 빈 칸입니다.</returns>
    public CellData GetCellAtScreen(int screenX, int screenY)
    {
        if (!CurrentStage || !CurrentStage.HasValidSize) return default;
        ToLocalCoordinates(screenX, screenY, Orientation.QuarterTurns, out int localX, out int localY);
        return CurrentStage.GetCell(StageData.GetIndex(CurrentFace, localX, localY));
    }

    /// <summary>현재 화면 회전을 반영한 NPC의 초기 출발 화면 방향을 반환합니다.</summary>
    /// <returns>미리보기 화면에서 NPC 화살표가 가리켜야 할 방향입니다.</returns>
    public CubeEdge GetNpcScreenDirection()
    {
        if (!CurrentStage) return CubeEdge.East;
        return (CubeEdge)(((int)CurrentStage.NpcStartDirection + Orientation.QuarterTurns) & 3);
    }

    /// <summary>지정한 면의 영문 단일 기호(F/B/L/R/U/D)를 반환합니다.</summary>
    /// <param name="face">기호로 변환할 큐브 면입니다.</param>
    /// <returns>면 식별 기호 문자열입니다.</returns>
    public static string GetFaceCode(FaceType face) => face switch
    {
        FaceType.Front => "F",
        FaceType.Back => "B",
        FaceType.Left => "L",
        FaceType.Right => "R",
        FaceType.Top => "U",
        FaceType.Bottom => "D",
        _ => "?"
    };

    /// <summary>현재 면을 기호와 한글 설명으로 조합한 표시 문구를 반환합니다.</summary>
    /// <param name="face">표시할 큐브 면입니다.</param>
    /// <returns>"현재 면 : F (앞면)" 형식의 표시 문구입니다.</returns>
    public static string FormatFaceLabel(FaceType face) => face switch
    {
        FaceType.Front => "현재 면 : F (앞면)",
        FaceType.Back => "현재 면 : B (뒷면)",
        FaceType.Left => "현재 면 : L (좌측)",
        FaceType.Right => "현재 면 : R (우측)",
        FaceType.Top => "현재 면 : U (윗면)",
        FaceType.Bottom => "현재 면 : D (아랫면)",
        _ => "현재 면 : -"
    };

    #endregion

    #region Private Methods

    /// <summary>스테이지 데이터에서 플레이어가 배치된 면을 찾아 시작 면으로 반환합니다.</summary>
    /// <param name="stage">탐색할 스테이지 원본입니다.</param>
    /// <returns>플레이어가 위치한 면이며 없으면 Front입니다.</returns>
    private static FaceType FindPlayerFace(StageData stage)
    {
        if (!stage || !stage.HasValidSize) return FaceType.Front;
        for (int i = 0; i < StageData.CellCount; i++)
        {
            if (stage.GetCell(i).Occupant == MapObjectType.Player)
                return CubeBoard.FaceOf(i);
        }
        return FaceType.Front;
    }

    /// <summary>시계 방향 90도 회전이 적용된 화면 격자 좌표를 원본 면의 로컬 좌표로 역변환합니다.</summary>
    /// <param name="screenX">화면 기준 열 번호(0~4)입니다.</param>
    /// <param name="screenY">화면 기준 행 번호(0~4)입니다.</param>
    /// <param name="quarterTurns">시계 방향 90도 회전 횟수(0~3)입니다.</param>
    /// <param name="localX">변환된 원본 면 열 번호입니다.</param>
    /// <param name="localY">변환된 원본 면 행 번호입니다.</param>
    private static void ToLocalCoordinates(int screenX, int screenY, int quarterTurns, out int localX, out int localY)
    {
        const int last = StageData.FaceSize - 1;
        switch (quarterTurns & 3)
        {
            case 1:
                localX = last - screenY;
                localY = screenX;
                break;
            case 2:
                localX = last - screenX;
                localY = last - screenY;
                break;
            case 3:
                localX = screenY;
                localY = last - screenX;
                break;
            default:
                localX = screenX;
                localY = screenY;
                break;
        }
    }

    #endregion
}
