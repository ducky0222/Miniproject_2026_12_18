/// <summary>검증된 스테이지의 초기 배치를 원본과 독립적인 상호작용 보드로 옮깁니다.</summary>
internal static class InteractionBoardFactory
{
    #region Public Methods

    /// <summary>플레이어와 목표를 점유물에서 분리하고 구멍이 한 쌍일 때만 연결합니다.</summary>
    /// <param name="stage">칸 수와 카탈로그 등록 여부를 확인한 스테이지입니다.</param>
    /// <param name="start">유일한 플레이어의 시작 칸입니다.</param>
    /// <param name="holes">연결 가능 여부를 안내할 전체 구멍 수입니다.</param>
    /// <returns>첫 이동 전의 보드입니다.</returns>
    internal static InteractionBoard Create(StageData stage, int start, out int holes)
    {
        var board = new InteractionBoard { Player = start };
        holes = 0;
        for (int i = 0; i < StageData.CellCount; i++)
        {
            var cell = stage.GetCell(i);
            board.Goals[i] = cell.Occupant == MapObjectType.Goal;
            // DefinitionFor에서 사용하는 분류별 시작값과 같은 순서로 세부 번호를 해석합니다.
            board.Cells[i] = cell.Occupant switch
            {
                MapObjectType.StaticWall => InteractionPiece.Fixed,
                MapObjectType.Npc => InteractionPiece.Npc,
                MapObjectType.Item => InteractionPiece.Fire + cell.Subtype,
                MapObjectType.InteractableWall => InteractionPiece.Ice + cell.Subtype,
                MapObjectType.Dig => InteractionPiece.Hole + cell.Subtype,
                _ => InteractionPiece.Empty
            };
            if (board.Cells[i] != InteractionPiece.Hole) continue;
            if (++holes == 1) board.HoleA = i;
            else if (holes == 2) board.HoleB = i;
        }
        if (holes != 2) board.HoleA = board.HoleB = -1;
        return board;
    }

    #endregion
}
