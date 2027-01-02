using UnityEngine;

/// <summary>맵 하나의 NPC 출발 조건, 실행 기록과 걸음별 회전 및 이동 시간을 관리합니다.</summary>
internal sealed class NpcRunController
{
    #region Constants and Fields

    // 회전이 끝나기 전에 걷기 시작할 수 있어 제자리 대기는 별도로 계산합니다.
    private float _holdRemaining;

    #endregion

    #region Properties

    /// <summary>NPC와 목표가 하나씩 있을 때만 유효한 출발 칸입니다.</summary>
    internal int StartIndex { get; private set; } = -1;
    /// <summary>실행 중인 경로 판정입니다. 배치 단계에는 비어 있습니다.</summary>
    internal NpcRun Run { get; private set; }
    /// <summary>실행을 취소하거나 실패했을 때 돌아갈 배치 방향입니다.</summary>
    internal CubeOrientation SavedOrientation { get; private set; }
    /// <summary>제자리 대기를 제외한 현재 걸음의 진행 시간입니다.</summary>
    internal float Elapsed { get; private set; }
    /// <summary>방향 전환 애니메이션이 끝나기까지 남은 시간입니다.</summary>
    internal float TurnRemaining { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>점유물과 겹친 목표도 빠뜨리지 않도록 두 종류를 독립적으로 셉니다.</summary>
    internal void InspectBoard(InteractionBoard board)
    {
        int start = -1, npcs = 0, goals = 0;
        for (int i = 0; i < board.Cells.Length; i++)
        {
            if (board.Goals[i]) goals++;
            if (board.Cells[i] != InteractionPiece.Npc) continue;
            start = i;
            npcs++;
        }
        StartIndex = npcs == 1 && goals == 1 ? start : -1;
    }

    /// <summary>현재 배치와 방향을 보존하고 새 경로 판정을 시작합니다.</summary>
    internal void Begin(InteractionBoard board, CubeOrientation orientation, CubeEdge heading, int minTick)
    {
        SavedOrientation = orientation;
        Run = new NpcRun(board, StartIndex, heading) { MinOverloadTick = minTick };
    }

    /// <summary>배치로 복귀할 때 실행 기록과 걸음 시간을 비웁니다.</summary>
    internal void End()
    {
        Run = null;
        ResetStep();
    }

    /// <summary>새 걸음이나 도착 연출로 전환할 때 이전 진행 시간을 지웁니다.</summary>
    internal void ResetStep()
    {
        Elapsed = TurnRemaining = _holdRemaining = 0f;
    }

    /// <summary>회전 시간 중 제자리에서 대기할 구간을 설정합니다.</summary>
    internal void BeginTurn(float duration, float holdRatio)
    {
        TurnRemaining = duration;
        _holdRemaining = duration * Mathf.Clamp01(holdRatio);
    }

    /// <summary>일반 프레임과 직전 걸음의 잔여 시간에 같은 회전 및 대기 규칙을 적용합니다.</summary>
    /// <returns>제자리 대기를 마쳐 이동을 갱신할 수 있으면 true입니다.</returns>
    internal bool Advance(float delta, out bool turnFinished)
    {
        turnFinished = false;
        if (TurnRemaining > 0f)
        {
            TurnRemaining = Mathf.Max(0f, TurnRemaining - delta);
            turnFinished = TurnRemaining <= 0f;
        }
        if (_holdRemaining > 0f)
        {
            float wait = Mathf.Min(delta, _holdRemaining);
            _holdRemaining -= wait;
            delta -= wait;
            if (delta <= 0f) return false;
        }
        Elapsed += delta;
        return true;
    }

    #endregion
}
