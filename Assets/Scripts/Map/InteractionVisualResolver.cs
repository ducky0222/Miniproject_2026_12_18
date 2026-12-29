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
            Ice when hit.AfterPiece == Puddle && (hit.SourcePiece == Fire || hit.BeforePiece == Fire) => Melt,
            Ice when hit.AfterPiece == Water => BreakToWater,
            Ice => Sink,
            Rock when hit.SourcePiece == Grass || hit.BeforePiece == Grass ||
                hit.SourcePiece == Spikes || hit.BeforePiece == Spikes => Break,
            Rock => Sink,
            // 구멍은 직접 낙하가 끝난 뒤에만 닫습니다. 반대편 출구도 여기서는 재생하지 않습니다.
            Spikes or Pit or Puddle => Fade,
            _ => null
        };
    }

    /// <summary>직접 낙하 또는 흙을 밀어 넣은 입구만 닫습니다.</summary>
    internal static MapObjectAnimationType? HoleStage(InteractionEvent hit)
    {
        if (hit.Wave != 0 || hit.BeforePiece != Hole) return null;
        if (hit.Kind == InteractionEventKind.HoleFall && InteractionBoard.IsObstacle(hit.SourcePiece)) return Fade;
        // 연결 출구의 제거 이벤트는 입구를 출발 칸으로 기록합니다.
        return hit.Kind == InteractionEventKind.Remove && hit.SourcePiece == Dirt &&
            CubeTopology.GetOppositeIndex(hit.SourceTile) != hit.Tile ? Fade : null;
    }

    /// <summary>마지막 프레임이 이미 물웅덩이, 물, 풀인 변환 클립을 구분합니다.</summary>
    private static bool ShowsResult(MapObjectAnimationType? exit) =>
        exit is Melt or BreakToWater or Condense or BreakToGrass;

    /// <summary>비어 있거나 점유물이 유지되는 칸에는 생성 클립을 요청하지 않습니다.</summary>
    internal static MapObjectAnimationType? Enter(InteractionEvent hit)
    {
        if (hit.BeforePiece == hit.AfterPiece || hit.Kind == InteractionEventKind.HoleArrive) return null;
        if (hit.Wave == 0 && hit.SourcePiece == hit.AfterPiece) return null;
        if (ShowsResult(Exit(hit, hit.BeforePiece)) || ShowsResult(Exit(hit, hit.SourcePiece))) return null;
        return hit.AfterPiece switch
        {
            Empty => null,
            Ice or Tree => Grow,
            Pit or Puddle or Spikes => Fill,
            _ => Spawn
        };
    }
}
