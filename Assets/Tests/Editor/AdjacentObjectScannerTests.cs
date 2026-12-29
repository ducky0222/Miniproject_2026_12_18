using NUnit.Framework;
using Vector3 = UnityEngine.Vector3;
using Vector3Int = UnityEngine.Vector3Int;
using static FaceType;
using static InteractionPiece;

/// <summary>게임의 연결표와 독립적인 정육면체 공간 축으로 화면별 탐색 결과를 검증합니다.</summary>
public sealed class AdjacentObjectScannerTests
{
    // 면 순서는 FaceType에 맞추며 앞면에서 화면 오른쪽을 +X, 위를 +Y로 둡니다.
    private static readonly Vector3Int[] Normals = { Vector3Int.forward, Vector3Int.back,
        Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
    // 매 검사에서 동일한 결과 배열을 다시 사용합니다.
    private readonly AdjacentObjectScanner.Hit[] _hits = new AdjacentObjectScanner.Hit[20];

    #region Public Methods

    /// <summary>6면·4회전·20줄의 모든 깊이를 독립적으로 계산한 월드 좌표와 대조합니다.</summary>
    [Test]
    public void EveryViewMatchesCubeGeometry()
    {
        var board = new InteractionBoard { Player = -1 };
        for (int f = 0; f < 6; f++)
        for (int turns = 0; turns < 4; turns++)
        {
            var normal = Normals[f];
            var up = Up((FaceType)f);
            var right = Cross(up, normal);
            for (int i = 0; i < turns; i++) (right, up) = (up, -right);
            var dirs = new[] { up, right, -up, -right };
            for (int depth = 1; depth <= 5; depth++)
            {
                System.Array.Clear(board.Cells, 0, board.Cells.Length);
                var expected = new int[20];
                for (int side = 0; side < 4; side++)
                for (int line = 0; line < 5; line++)
                {
                    var target = (FaceType)System.Array.IndexOf(Normals, dirs[side]);
                    var tangent = side % 2 == 0 ? right : up;
                    var offset = normal * (3 - depth) + tangent * (line - 2);
                    var y = Up(target);
                    int xIndex = Dot(offset, Cross(y, dirs[side])) + 2;
                    int index = StageData.GetIndex(target, xIndex, Dot(offset, y) + 2);
                    expected[side * 5 + line] = index;
                    board.Cells[index] = Fixed;
                }
                AdjacentObjectScanner.Scan(board, (FaceType)f, new CubeOrientation(turns), _hits);
                for (int slot = 0; slot < 20; slot++)
                {
                    Assert.AreEqual(expected[slot], _hits[slot].Index, $"면 {f}, 회전 {turns}, 줄 {slot}, 거리 {depth}");
                    Assert.AreEqual(depth, _hits[slot].Distance);
                }
            }
        }
    }

    /// <summary>함정과 도착지를 통과하고 가장 가까운 대상만 남기며 빈 줄은 이전 결과를 지웁니다.</summary>
    [Test]
    public void SkipsTrapsAndDoesNotCrossSecondEdge()
    {
        var board = new InteractionBoard { Player = StageData.GetIndex(Front, 2, 2) };
        int first = StageData.GetIndex(Top, 0, 0);
        board.Cells[first] = Hole;
        board.Cells[first + 5] = Puddle;
        board.Cells[first + 10] = Pit;
        board.Cells[first + 15] = Spikes;
        board.Cells[first + 20] = Rock;
        board.Goals[first + 1] = true;
        board.Cells[first + 6] = Fire;
        board.Cells[first + 11] = Ice;
        AdjacentObjectScanner.Scan(board, Front, default, _hits);
        Assert.AreEqual(5, _hits[0].Distance);
        Assert.AreEqual(first + 6, _hits[1].Index);
        board.Cells[first + 20] = board.Cells[first + 6] = board.Cells[first + 11] = Empty;
        for (int i = 0; i < 25; i++) board.Cells[StageData.GetIndex(Back, 0, 0) + i] = Fixed;
        AdjacentObjectScanner.Scan(board, Front, default, _hits);
        foreach (var hit in _hits) Assert.AreEqual(0, hit.Distance);
    }

    /// <summary>실행 중 캐릭터 위치가 원래 배치와 다를 때 출발 칸의 잔상이 없어야 합니다.</summary>
    [Test]
    public void LiveActorsReplacePlacementMarkers()
    {
        int first = StageData.GetIndex(Top, 0, 0);
        var board = new InteractionBoard { Player = first };
        board.Cells[first + 1] = InteractionPiece.Npc;
        board.Cells[first + 2] = Water;
        board.Cells[first + 6] = Tree;
        AdjacentObjectScanner.Scan(board, Front, default, _hits);
        Assert.AreEqual(AdjacentObjectScanner.Target.Player, _hits[0].Kind);
        Assert.AreEqual(AdjacentObjectScanner.Target.Npc, _hits[1].Kind);
        AdjacentObjectScanner.Scan(board, Front, default, _hits, first + 3, first + 2);
        Assert.AreEqual(0, _hits[0].Distance);
        Assert.AreEqual(first + 6, _hits[1].Index);
        Assert.AreEqual(AdjacentObjectScanner.Target.Npc, _hits[2].Kind);
        Assert.AreEqual(AdjacentObjectScanner.Target.Player, _hits[3].Kind);
        Assert.AreEqual(Water, board.Cells[first + 2]);
    }

    /// <summary>모든 원소와 장애물, 도착지점 위의 점유물을 확인합니다.</summary>
    [Test]
    public void IncludesAllItemsAndWalls()
    {
        var board = new InteractionBoard();
        int index = StageData.GetIndex(Top, 0, 0);
        board.Goals[index] = true;
        foreach (var piece in new[] { Fire, Water, Dirt, Grass, Wind, Ice, Tree, Rock, Fixed })
        {
            board.Cells[index] = piece;
            AdjacentObjectScanner.Scan(board, Front, default, _hits);
            Assert.AreEqual(AdjacentObjectScanner.Target.Object, _hits[0].Kind);
            Assert.AreEqual(index, _hits[0].Index);
        }
    }

    #endregion

    #region Private Methods

    /// <summary>큐브를 펼치기 전 각 면의 위쪽 방향을 구합니다.</summary>
    /// <param name="face">기준 면입니다.</param>
    /// <returns>회전 전 위쪽 단위 벡터입니다.</returns>
    private static Vector3Int Up(FaceType face) =>
        face == Top ? Vector3Int.back : face == Bottom ? Vector3Int.forward : Vector3Int.up;

    /// <summary>서로 직교하는 두 정수 축의 외적을 구합니다.</summary>
    /// <param name="a">첫 축입니다.</param>
    /// <param name="b">둘째 축입니다.</param>
    /// <returns>두 축에 수직인 단위 벡터입니다.</returns>
    private static Vector3Int Cross(Vector3Int a, Vector3Int b) => Vector3Int.RoundToInt(Vector3.Cross(a, b));

    /// <summary>칸의 변위를 면의 축에 투영합니다.</summary>
    /// <param name="a">중심으로부터의 변위입니다.</param>
    /// <param name="b">대상 축입니다.</param>
    /// <returns>해당 축으로 이동한 칸 수입니다.</returns>
    private static int Dot(Vector3Int a, Vector3Int b) => (int)Vector3.Dot(a, b);

    #endregion
}
