/// <summary>최초 충돌은 0단계이며 확산마다 단계가 하나씩 증가합니다.</summary>
internal readonly struct InteractionEvent
{
    #region Constants and Fields

    internal readonly int Wave;
    internal readonly InteractionEventKind Kind;
    // 직접 밀기에서는 마지막으로 밀린 칸, 확산에서는 최초로 유입된 경로의 중심 칸입니다.
    internal readonly int SourceTile;
    internal readonly int Tile;
    internal readonly InteractionPiece BeforePiece;
    internal readonly InteractionPiece SourcePiece;
    internal readonly InteractionPiece AfterPiece;
    // 구멍 도착 이벤트에서는 진입 당시의 방향을 유지합니다.
    internal readonly CubeEdge Direction;

    #endregion

    #region Constructor

    internal InteractionEvent(int wave, InteractionEventKind kind, int sourceTile, int tile,
        InteractionPiece beforePiece, InteractionPiece sourcePiece, InteractionPiece afterPiece, CubeEdge direction)
    {
        Wave = wave;
        Kind = kind;
        SourceTile = sourceTile;
        Tile = tile;
        BeforePiece = beforePiece;
        SourcePiece = sourcePiece;
        AfterPiece = afterPiece;
        Direction = direction;
    }

    #endregion
}
