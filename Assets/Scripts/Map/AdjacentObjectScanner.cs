using System;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

/// <summary>현재 화면에 보이지 않는 목표(Goal)와 NPC의 화면 기준 방향을 계산합니다. 보드와 화면을 변경하지 않습니다.</summary>
internal static class AdjacentObjectScanner
{
    #region Constants and Types

    /// <summary>단일 대상(Goal 또는 NPC)의 화면 바깥 방향 마커 정보입니다.</summary>
    internal readonly struct Marker
    {
        /// <summary>현재 화면에 보이지 않아 마커를 표시해야 하면 true입니다.</summary>
        internal bool Visible { get; }
        /// <summary>현재 화면 기준 마커를 표시할 변의 방향입니다.</summary>
        internal CubeEdge Direction { get; }
        /// <summary>대상이 현재 면의 정반대편 면(2회전 거리)에 있으면 true입니다.</summary>
        internal bool IsOpposite { get; }
        /// <summary>대상의 전체 보드 인덱스입니다. Visible이 false면 -1입니다.</summary>
        internal int Index { get; }

        /// <summary>화면 바깥 대상의 마커 정보를 초기화합니다.</summary>
        /// <param name="visible">마커를 표시할지 여부입니다.</param>
        /// <param name="direction">화면 기준 방향입니다.</param>
        /// <param name="isOpposite">정반대편 면 여부입니다.</param>
        /// <param name="index">보드의 칸 번호입니다.</param>
        internal Marker(bool visible, CubeEdge direction, bool isOpposite, int index)
        {
            Visible = visible;
            Direction = direction;
            IsOpposite = isOpposite;
            Index = visible ? index : -1;
        }
    }

    /// <summary>현재 화면 기준 Goal과 NPC 두 마커의 스냅샷입니다.</summary>
    internal readonly struct Snapshot
    {
        /// <summary>목표 지점('G') 마커 정보입니다.</summary>
        internal Marker Goal { get; }
        /// <summary>NPC('N') 마커 정보입니다.</summary>
        internal Marker Npc { get; }

        /// <summary>Goal과 NPC 마커를 묶어 보관합니다.</summary>
        /// <param name="goal">목표 지점 마커 정보입니다.</param>
        /// <param name="npc">NPC 마커 정보입니다.</param>
        internal Snapshot(Marker goal, Marker npc)
        {
            Goal = goal;
            Npc = npc;
        }
    }

    #endregion

    #region Internal Methods

    /// <summary>현재 화면에 보이지 않는 Goal과 NPC의 방향 마커를 계산합니다.</summary>
    /// <param name="board">현재 확정된 보드입니다.</param>
    /// <param name="face">화면에 표시 중인 면입니다.</param>
    /// <param name="orientation">표시 면의 시계 방향 회전입니다.</param>
    /// <param name="npcIndex">실행 중인 NPC의 실시간 칸 번호입니다. null이면 보드 배치의 NPC 위치를 사용합니다.</param>
    /// <returns>Goal과 NPC의 마커 스냅샷입니다.</returns>
    internal static Snapshot Scan(InteractionBoard board, FaceType face, CubeOrientation orientation, int? npcIndex = null)
    {
        if (board == null) throw new ArgumentNullException(nameof(board));
        int goalTile = FindGoal(board);
        int npcTile = npcIndex ?? FindNpc(board);
        return new Snapshot(
            Locate(goalTile, face, orientation),
            Locate(npcTile, face, orientation));
    }

    /// <summary>단일 칸이 현재 화면 바깥에 있을 때 표시할 변 방향과 뒷면 여부를 계산합니다.</summary>
    /// <param name="targetIndex">대상 칸 번호입니다. 음수이거나 범위를 벗어나면 미표시입니다.</param>
    /// <param name="face">현재 화면에 표시 중인 면입니다.</param>
    /// <param name="orientation">현재 화면의 시계 방향 회전입니다.</param>
    /// <returns>계산된 마커 정보입니다.</returns>
    internal static Marker Locate(int targetIndex, FaceType face, CubeOrientation orientation)
    {
        if ((uint)targetIndex >= StageData.CellCount) return default;
        var targetFace = CubeBoard.FaceOf(targetIndex);
        if (targetFace == face) return default;

        for (int side = 0; side < 4; side++)
        {
            var screen = (CubeEdge)side;
            var local = orientation.ToLocalDirection(screen);
            if (CubeTopology.Cross(face, local, 0).Face == targetFace)
                return new Marker(true, screen, false, targetIndex);
        }

        // 정반대편 면은 현재 면으로 관통 투영한 좌표를 기준으로 가장 가까운 화면 변을 선택합니다.
        int projected = CubeTopology.GetOppositeIndex(targetIndex);
        int px = projected % StageData.FaceSize;
        int py = projected / StageData.FaceSize % StageData.FaceSize;
        const int last = StageData.FaceSize - 1;
        var best = CubeEdge.North;
        int bestDistance = int.MaxValue;
        for (int side = 0; side < 4; side++)
        {
            var screen = (CubeEdge)side;
            int distance = orientation.ToLocalDirection(screen) switch
            {
                CubeEdge.North => last - py,
                CubeEdge.East => last - px,
                CubeEdge.South => py,
                _ => px
            };
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = screen;
            }
        }
        return new Marker(true, best, true, targetIndex);
    }

    #endregion

    #region Private Methods

    /// <summary>보드에서 첫 번째 목표 칸 인덱스를 찾습니다.</summary>
    private static int FindGoal(InteractionBoard board)
    {
        for (int i = 0; i < board.Goals.Length; i++)
            if (board.Goals[i]) return i;
        return -1;
    }

    /// <summary>보드에서 초기 배치된 NPC 칸 인덱스를 찾습니다.</summary>
    private static int FindNpc(InteractionBoard board)
    {
        for (int i = 0; i < board.Cells.Length; i++)
            if (board.Cells[i] == InteractionPiece.Npc) return i;
        return -1;
    }

    #endregion
}
