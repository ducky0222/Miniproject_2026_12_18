using static InteractionPiece;
using static MapObjectAnimationType;

/// <summary>확정한 반응에서 퇴장 대상과 결과물의 재생 상태만 선택합니다.</summary>
internal static class InteractionVisualResolver
{
    /// <summary>같은 충돌의 소모·이동 가능 알림을 중복된 칸 교체로 처리하지 않습니다.</summary>
    internal static bool ChangesTile(InteractionEvent hit) =>
        hit.Kind != InteractionEventKind.ConsumeItem &&
        (hit.Kind != InteractionEventKind.SetMobile || hit.Wave == 0);

    /// <summary>기존 칸 또는 직접 밀린 물체에 적용할 퇴장 연출을 반환합니다.</summary>
    internal static MapObjectAnimationType? Exit(InteractionEvent hit, InteractionPiece piece)
    {
        if (InteractionBoard.IsItem(piece)) return ConsumeItem;
        if (hit.Kind == InteractionEventKind.HoleFall && InteractionBoard.IsObstacle(piece)) return HoleFall;
        if (piece == hit.AfterPiece) return null;
        return piece switch
        {
            Tree when hit.AfterPiece == Pit => Burn,
            Tree when hit.AfterPiece == Grass => hit.BeforePiece == Spikes || hit.SourcePiece == Spikes
                ? BreakToGrass : Condense,
            Ice when hit.AfterPiece == Puddle => Melt,
            Ice when hit.AfterPiece == Water => BreakToWater,
            Ice => Sink,
            Rock when hit.SourcePiece == Grass || hit.SourcePiece == Spikes || hit.BeforePiece == Spikes => Break,
            Rock => Sink,
            Hole when InteractionBoard.IsTrap(hit.AfterPiece) => null,
            Hole or Spikes or Pit or Puddle => Fade,
            _ => null
        };
    }

    /// <summary>비어 있거나 점유물이 유지되는 칸에는 생성 클립을 요청하지 않습니다.</summary>
    internal static MapObjectAnimationType? Enter(InteractionEvent hit)
    {
        if (hit.BeforePiece == hit.AfterPiece || hit.Kind == InteractionEventKind.HoleArrive) return null;
        return hit.AfterPiece switch
        {
            Empty => null,
            Ice or Tree => Grow,
            Pit or Puddle or Spikes => Fill,
            _ => Spawn
        };
    }
}
