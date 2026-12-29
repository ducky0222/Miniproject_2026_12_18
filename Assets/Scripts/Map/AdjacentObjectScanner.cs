using System;
using static InteractionPiece;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

/// <summary>화면 기준 네 변에서 인접면 안쪽으로 한 줄씩 탐색합니다. 보드와 화면을 변경하지 않습니다.</summary>
internal static class AdjacentObjectScanner
{
    #region Constants and Types

    // 각 변에 타일 수만큼 결과 슬롯을 할당합니다.
    internal const int SlotCount = 4 * StageData.FaceSize;

    /// <summary>표시할 스프라이트의 원본을 구분합니다. None은 빈 줄입니다.</summary>
    internal enum Target { None, Object, Player, Npc }

    /// <summary>한 줄에서 경계에 가장 가까운 대상입니다. 기본값은 검색 결과가 없는 줄입니다.</summary>
    internal readonly struct Hit
    {
        /// <summary>캐릭터 또는 보드 오브젝트 중 참조할 대상입니다.</summary>
        internal Target Kind { get; }
        /// <summary>대상의 전체 보드 인덱스입니다. 빈 줄에서는 사용하지 않습니다.</summary>
        internal int Index { get; }
        /// <summary>경계 바로 너머가 1이며 대상이 없으면 0입니다.</summary>
        internal int Distance { get; }

        /// <summary>발견한 대상의 위치와 거리를 보존합니다.</summary>
        /// <param name="kind">표시 대상 종류입니다.</param>
        /// <param name="index">보드의 칸 번호입니다.</param>
        /// <param name="distance">경계부터 센 칸 수입니다.</param>
        internal Hit(Target kind, int index, int distance)
        {
            Kind = kind;
            Index = index;
            Distance = distance;
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>상·우·하·좌 순으로 탐색합니다. 상하는 왼쪽부터, 좌우는 아래부터 기록합니다.</summary>
    /// <param name="board">현재 확정된 보드입니다.</param>
    /// <param name="face">화면에 표시 중인 면입니다.</param>
    /// <param name="orientation">표시 면의 시계 방향 회전입니다.</param>
    /// <param name="results">호출자가 재사용하는 SlotCount개 이상의 결과 버퍼입니다.</param>
    /// <param name="playerIndex">관찰자 위치입니다. 생략하면 배치된 플레이어 위치를 사용합니다.</param>
    /// <param name="npcIndex">이동 중 NPC 위치입니다. 생략하면 초기 배치 표식을 사용합니다.</param>
    internal static void Scan(InteractionBoard board, FaceType face, CubeOrientation orientation,
        Span<Hit> results, int? playerIndex = null, int? npcIndex = null)
    {
        if (board == null) throw new ArgumentNullException(nameof(board));
        if (results.Length < SlotCount) throw new ArgumentException("네 변의 결과를 담을 공간이 부족합니다.", nameof(results));

        const int size = StageData.FaceSize;
        for (int side = 0; side < 4; side++)
        {
            var screen = (CubeEdge)side;
            var outward = orientation.ToLocalDirection(screen);
            var along = orientation.ToLocalDirection(screen is CubeEdge.North or CubeEdge.South
                ? CubeEdge.East : CubeEdge.North);
            for (int line = 0; line < size; line++)
            {
                int offset = along is CubeEdge.West or CubeEdge.South ? size - 1 - line : line;
                var entry = CubeTopology.Cross(face, outward, offset);
                int index = StageData.GetIndex(entry.Face, entry.X, entry.Y);
                results[side * size + line] = FindNearest(board, index, entry.Direction,
                    playerIndex ?? board.Player, npcIndex);
            }
        }
    }

    #endregion

    #region Private Methods

    /// <summary>인접면 안에서만 탐색하며 현재 캐릭터가 다른 점유물과 겹치면 캐릭터를 우선합니다.</summary>
    /// <param name="board">초기 NPC 표식과 점유물을 보관하는 보드입니다.</param>
    /// <param name="index">인접면의 첫 번째 칸입니다.</param>
    /// <param name="direction">경계를 넘은 뒤 진행 방향입니다.</param>
    /// <param name="player">실제 플레이어 또는 관찰자 위치입니다.</param>
    /// <param name="npc">실행 중인 NPC의 위치입니다. null이면 배치 단계입니다.</param>
    /// <returns>첫 표시 대상이며 줄 전체가 비어 있으면 기본값입니다.</returns>
    private static Hit FindNearest(InteractionBoard board, int index, CubeEdge direction, int player, int? npc)
    {
        for (int distance = 1; distance <= StageData.FaceSize; distance++)
        {
            var piece = board.Cells[index];
            if (index == npc || (!npc.HasValue && piece == InteractionPiece.Npc))
                return new Hit(Target.Npc, index, distance);
            if (index == player) return new Hit(Target.Player, index, distance);
            if (InteractionBoard.IsItem(piece) || piece is Fixed or Ice or Tree or Rock)
                return new Hit(Target.Object, index, distance);

            if (distance < StageData.FaceSize) index = CubeBoard.Advance(index, direction, out _);
        }
        return default;
    }

    #endregion
}
