using static InteractionPiece;

/// <summary>앞면 중앙에서 오른쪽 입력으로 확인하는 테스트 배치 모음이다.</summary>
internal static class InteractionExamples
{
    // 오른쪽 이동으로 검증할 첫 물체, 대상, 기대 결과입니다. 특수 배치는 배열 순서에 따라 구성합니다.
    internal static readonly (InteractionPiece First, InteractionPiece Target, InteractionPiece Expected)[] Cases =
    {
        (Fire, Ice, Puddle), (Fire, Tree, Pit), (Water, Ice, Ice), (Water, Tree, Tree),
        (Dirt, Tree, Grass), (Grass, Rock, Empty), (Wind, Ice, Ice), (Wind, Tree, Tree), (Wind, Rock, Rock),
        (Water, Hole, Puddle), (Fire, Hole, Pit), (Dirt, Hole, Empty), (Water, Pit, Dirt),
        (Fire, Puddle, Water), (Dirt, Spikes, Rock), (Grass, Puddle, Tree), (Grass, Pit, Fire),
        (Ice, Hole, Empty), (Ice, Puddle, Puddle), (Ice, Pit, Empty), (Ice, Spikes, Water),
        (Tree, Hole, Empty), (Tree, Puddle, Grass), (Tree, Pit, Pit), (Tree, Spikes, Grass),
        (Rock, Hole, Empty), (Rock, Puddle, Empty), (Rock, Pit, Empty), (Rock, Spikes, Spikes),
        (Water, Fire, Puddle), (Water, Ice, Ice), (Fire, Rock, Rock), (Water, Ice, Ice),
        (Water, Ice, Ice), (Dirt, Empty, Dirt), (Empty, Pit, Pit)
    };

    /// <summary>지정한 예제를 원본과 독립적으로 실행할 새 보드를 만듭니다.</summary>
    /// <param name="number">Cases 범위 안의 0부터 시작하는 인덱스입니다.</param>
    /// <returns>플레이어와 반응 대상이 배치된 초기 보드입니다.</returns>
    internal static InteractionBoard Create(int number)
    {
        var (first, target, _) = Cases[number];
        var board = new InteractionBoard { Player = 11 };
        var cells = board.Cells;
        cells[12] = first;
        cells[13] = target;
        if (first is Ice or Tree or Rock)
        {
            board.Player = 10;
            cells[11] = Wind;
        }
        if (target == Hole)
        {
            board.HoleA = 13;
            board.HoleB = StageData.GetIndex(FaceType.Back, 1, 2);
            cells[board.HoleB] = Hole;
        }
        switch (number)
        {
            case 29: cells[14] = Ice; break;
            case 30: cells[18] = Fire; break;
            case 32: cells[18] = cells[8] = Fixed; break;
            case 33:
                board.Player = 21;
                cells[12] = cells[13] = Empty;
                cells[22] = Water;
                cells[23] = Ice;
                break;
            case 34: board.Goals[13] = true; break;
        }
        return board;
    }
}
