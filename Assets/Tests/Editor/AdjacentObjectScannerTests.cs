using NUnit.Framework;
using Vector3 = UnityEngine.Vector3;
using Vector3Int = UnityEngine.Vector3Int;
using static FaceType;
using static InteractionPiece;

/// <summary>게임의 연결표와 독립적인 정육면체 3D 축으로 Goal과 NPC 방향 마커 계산을 검증합니다.</summary>
public sealed class AdjacentObjectScannerTests
{
    // 면 순서는 FaceType에 맞추며 앞면에서 화면 오른쪽을 +X, 위를 +Y로 둡니다.
    private static readonly Vector3Int[] Normals = { Vector3Int.forward, Vector3Int.back,
        Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };

    #region Public Methods

    /// <summary>현재 화면에 보이는 면에 위치한 Goal과 NPC는 마커를 표시하지 않아야 합니다.</summary>
    [Test]
    public void SameFaceReturnsHidden()
    {
        var board = new InteractionBoard();
        for (int f = 0; f < 6; f++)
        {
            var face = (FaceType)f;
            System.Array.Clear(board.Cells, 0, board.Cells.Length);
            System.Array.Clear(board.Goals, 0, board.Goals.Length);
            board.Goals[StageData.GetIndex(face, 1, 2)] = true;
            board.Cells[StageData.GetIndex(face, 3, 4)] = InteractionPiece.Npc;
            for (int turns = 0; turns < 4; turns++)
            {
                var snapshot = AdjacentObjectScanner.Scan(board, face, new CubeOrientation(turns));
                Assert.IsFalse(snapshot.Goal.Visible, $"같은 면 Goal 숨김 실패 · {face} 회전 {turns}");
                Assert.IsFalse(snapshot.Npc.Visible, $"같은 면 NPC 숨김 실패 · {face} 회전 {turns}");
            }
        }
    }

    /// <summary>6면·4회전의 모든 인접면에서 Goal과 NPC가 정확한 화면 방향과 비뒷면 상태로 계산됩니다.</summary>
    [Test]
    public void AdjacentFacesMatchCubeGeometry()
    {
        var board = new InteractionBoard();
        for (int f = 0; f < 6; f++)
        for (int turns = 0; turns < 4; turns++)
        {
            var normal = Normals[f];
            var up = Up((FaceType)f);
            var right = Cross(up, normal);
            for (int i = 0; i < turns; i++) (right, up) = (up, -right);
            var dirs = new[] { up, right, -up, -right };

            for (int side = 0; side < 4; side++)
            {
                var adjacentFace = (FaceType)System.Array.IndexOf(Normals, dirs[side]);
                int goalIndex = StageData.GetIndex(adjacentFace, 0, 4);
                int npcIndex = StageData.GetIndex(adjacentFace, 4, 0);
                System.Array.Clear(board.Cells, 0, board.Cells.Length);
                System.Array.Clear(board.Goals, 0, board.Goals.Length);
                board.Goals[goalIndex] = true;
                board.Cells[npcIndex] = InteractionPiece.Npc;

                var snapshot = AdjacentObjectScanner.Scan(board, (FaceType)f, new CubeOrientation(turns));
                Assert.IsTrue(snapshot.Goal.Visible);
                Assert.IsFalse(snapshot.Goal.IsOpposite);
                Assert.AreEqual((CubeEdge)side, snapshot.Goal.Direction, $"인접면 Goal 방향 · {f}/{turns}/{side}");
                Assert.AreEqual(goalIndex, snapshot.Goal.Index);

                Assert.IsTrue(snapshot.Npc.Visible);
                Assert.IsFalse(snapshot.Npc.IsOpposite);
                Assert.AreEqual((CubeEdge)side, snapshot.Npc.Direction, $"인접면 NPC 방향 · {f}/{turns}/{side}");
                Assert.AreEqual(npcIndex, snapshot.Npc.Index);
            }
        }
    }

    /// <summary>정반대편 면의 모든 25칸에 대해 6면·4회전 기준 가장 가까운 화면 변과 뒷면 플래그를 검증합니다.</summary>
    [Test]
    public void OppositeFacePicksClosestScreenEdge()
    {
        for (int f = 0; f < 6; f++)
        for (int turns = 0; turns < 4; turns++)
        {
            var normal = Normals[f];
            var up = Up((FaceType)f);
            var right = Cross(up, normal);
            for (int i = 0; i < turns; i++) (right, up) = (up, -right);
            var dirs = new[] { up, right, -up, -right };

            var oppositeFace = (FaceType)System.Array.IndexOf(Normals, -normal);
            var oppUp = Up(oppositeFace);
            var oppRight = Cross(oppUp, -normal);

            for (int y = 0; y < StageData.FaceSize; y++)
            for (int x = 0; x < StageData.FaceSize; x++)
            {
                int index = StageData.GetIndex(oppositeFace, x, y);
                // 3D 큐브 공간에서 해당 칸의 위치 벡터를 화면 네 방향 축에 투영해 가장 가까운 변을 구합니다.
                var worldOffset = oppRight * (x - 2) + oppUp * (y - 2);
                var expectedEdge = CubeEdge.North;
                int bestProjection = int.MinValue;
                for (int side = 0; side < 4; side++)
                {
                    int projection = Dot(worldOffset, dirs[side]);
                    if (projection > bestProjection)
                    {
                        bestProjection = projection;
                        expectedEdge = (CubeEdge)side;
                    }
                }

                var marker = AdjacentObjectScanner.Locate(index, (FaceType)f, new CubeOrientation(turns));
                Assert.IsTrue(marker.Visible);
                Assert.IsTrue(marker.IsOpposite);
                Assert.AreEqual(expectedEdge, marker.Direction,
                    $"뒷면 방향 오류 · 면 {(FaceType)f}, 회전 {turns}, 대상 {oppositeFace}({x},{y})");
                Assert.AreEqual(index, marker.Index);
            }
        }
    }

    /// <summary>실행 중 NPC 위치가 주어지면 초기 배치 칸 대신 실시간 위치를 추적합니다.</summary>
    [Test]
    public void LiveNpcPositionReplacesBoardMarker()
    {
        var board = new InteractionBoard { Player = StageData.GetIndex(Front, 2, 2) };
        board.Cells[StageData.GetIndex(Top, 2, 2)] = InteractionPiece.Npc;
        board.Goals[StageData.GetIndex(Right, 2, 2)] = true;

        var placed = AdjacentObjectScanner.Scan(board, Front, default);
        Assert.IsTrue(placed.Npc.Visible && placed.Npc.Direction == CubeEdge.North && !placed.Npc.IsOpposite);
        Assert.IsTrue(placed.Goal.Visible && placed.Goal.Direction == CubeEdge.East && !placed.Goal.IsOpposite);

        // NPC가 실행 중 현재 면(Front)으로 들어오면 N 마커를 숨겨야 합니다.
        var onScreen = AdjacentObjectScanner.Scan(board, Front, default, StageData.GetIndex(Front, 0, 0));
        Assert.IsFalse(onScreen.Npc.Visible);
        Assert.IsTrue(onScreen.Goal.Visible && onScreen.Goal.Direction == CubeEdge.East);

        // NPC가 실행 중 아래 면(Bottom)으로 이동하면 N 마커가 남쪽을 가리켜야 합니다.
        var movedSouth = AdjacentObjectScanner.Scan(board, Front, default, StageData.GetIndex(Bottom, 2, 2));
        Assert.IsTrue(movedSouth.Npc.Visible && movedSouth.Npc.Direction == CubeEdge.South && !movedSouth.Npc.IsOpposite);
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
