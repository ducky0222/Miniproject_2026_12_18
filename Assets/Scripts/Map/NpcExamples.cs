using static InteractionPiece;

/// <summary>각 이동 규칙과 첫 스테이지의 실패 및 성공을 재현하는 독립 배치입니다.</summary>
internal static class NpcExamples
{
    // 페이지 번호 순서로 테스트 목적을 표시합니다.
    internal static readonly string[] Names =
    {
        "직진", "우측 회전", "좌측 회전", "고립", "원소 통과", "플레이어 통과",
        "구멍", "물웅덩이", "불구덩이", "바위가시", "반복 경로", "면 전환",
        "도착지점 위 원소", "이동 가능한 바위", "첫 스테이지 · D 두 번 후 시작"
    };

    /// <summary>매번 새 보드를 만들어 이전 실행의 상태가 남지 않게 합니다.</summary>
    /// <param name="page">예제 이름 배열의 유효한 인덱스입니다.</param>
    /// <returns>원본 스테이지와 분리된 배치입니다.</returns>
    internal static InteractionBoard Create(int page)
    {
        var board = new InteractionBoard { Player = 6 };
        var cells = board.Cells;
        int start = 11, goal = 14;
        switch (page)
        {
            case 1: cells[12] = Fixed; goal = 1; break;
            case 2: cells[12] = cells[6] = Fixed; board.Player = 7; goal = 21; break;
            case 3: cells[12] = cells[6] = cells[16] = Fixed; board.Player = 7; break;
            case 4: cells[12] = Water; cells[13] = Fire; break;
            case 5: board.Player = 12; break;
            case 6:
                board.HoleA = 12;
                board.HoleB = StageData.GetIndex(FaceType.Back, 2, 2);
                cells[12] = cells[board.HoleB] = Hole;
                break;
            case 7: cells[12] = Puddle; break;
            case 8: cells[12] = Pit; break;
            case 9: cells[12] = Spikes; break;
            case 10:
                start = 16;
                board.Player = 12;
                goal = StageData.GetIndex(FaceType.Left, 1, 1);
                cells[19] = cells[3] = cells[5] = cells[21] = Fixed;
                break;
            case 11:
                start = StageData.GetIndex(FaceType.Top, 4, 2);
                goal = CubeBoard.Advance(start, CubeEdge.East, out _);
                break;
            case 12: cells[goal] = Grass; break;
            case 13: cells[12] = Rock; board.Mobile[12] = true; goal = 1; break;
            case 14:
                start = 15;
                board.Player = 18;
                cells[StageData.GetIndex(FaceType.Right, 0, 3)] = Water;
                cells[StageData.GetIndex(FaceType.Right, 1, 3)] = Pit;
                goal = StageData.GetIndex(FaceType.Right, 3, 3);
                break;
        }
        cells[start] = InteractionPiece.Npc;
        board.Goals[goal] = true;
        return board;
    }
}
