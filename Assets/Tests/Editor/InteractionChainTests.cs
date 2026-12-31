using NUnit.Framework;
using static FaceType;
using static InteractionPiece;

/// <summary>SYS-04 장애물·함정·구멍 연쇄 반응과 다단계 실패 롤백 규칙을 검증합니다.</summary>
public sealed class InteractionChainTests
{
    #region Public Methods

    /// <summary>STAGE-02 후면 배치처럼 불구덩이 확산이 인접 비이동 나무에 연쇄 확산되는지 확인합니다.</summary>
    [Test]
    public void Stage02TreeIntoPitChainsIntoAdjacentNonMobileTree()
    {
        var board = new InteractionBoard { Player = StageData.GetIndex(Back, 0, 2) };
        int mobileTree = StageData.GetIndex(Back, 1, 2);
        int centerPit = StageData.GetIndex(Back, 2, 2);
        int grass = StageData.GetIndex(Back, 3, 2);
        int staticTree = StageData.GetIndex(Back, 2, 1);

        board.Cells[mobileTree] = Tree;
        board.Mobile[mobileTree] = true;
        board.Cells[centerPit] = Pit;
        board.Cells[grass] = Grass;
        board.Cells[staticTree] = Tree;

        var next = board.Plan(CubeEdge.East, out _);

        Assert.IsNotNull(next);
        Assert.AreEqual(mobileTree, next.Player);
        Assert.AreEqual(Pit, next.Cells[mobileTree]);
        Assert.AreEqual(Pit, next.Cells[centerPit]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Back, 2, 3)]);
        Assert.AreEqual(Fire, next.Cells[grass]);
        Assert.AreEqual(Pit, next.Cells[staticTree]);
        Assert.IsFalse(next.Mobile[staticTree]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Back, 1, 1)]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Back, 3, 1)]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Back, 2, 0)]);
    }

    /// <summary>함정 확산이 비이동 장애물과 만나면 변환·제거 및 2차 확산을 발생시키는지 확인합니다.</summary>
    [Test]
    public void TrapSpreadTriggersObstacleChainReactionsRegardlessOfMobility()
    {
        // 얼음 + 물웅덩이 확산: 북쪽 비이동 얼음(2차 확산), 동쪽 비이동 나무(풀), 남쪽 비이동 바위(제거)
        var puddleBoard = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        puddleBoard.Cells[StageData.GetIndex(Front, 1, 2)] = Ice;
        puddleBoard.Mobile[StageData.GetIndex(Front, 1, 2)] = true;
        puddleBoard.Cells[StageData.GetIndex(Front, 2, 2)] = Puddle;
        puddleBoard.Cells[StageData.GetIndex(Front, 2, 3)] = Ice;
        puddleBoard.Cells[StageData.GetIndex(Front, 3, 2)] = Tree;
        puddleBoard.Cells[StageData.GetIndex(Front, 2, 1)] = Rock;

        var puddleNext = puddleBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(puddleNext);
        Assert.AreEqual(Puddle, puddleNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Puddle, puddleNext.Cells[StageData.GetIndex(Front, 2, 4)]);
        Assert.AreEqual(Puddle, puddleNext.Cells[StageData.GetIndex(Front, 1, 3)]);
        Assert.AreEqual(Puddle, puddleNext.Cells[StageData.GetIndex(Front, 3, 3)]);
        Assert.AreEqual(Grass, puddleNext.Cells[StageData.GetIndex(Front, 3, 2)]);
        Assert.AreEqual(Empty, puddleNext.Cells[StageData.GetIndex(Front, 2, 1)]);

        // 나무 + 불구덩이 확산: 북쪽 비이동 얼음(제거), 남쪽 비이동 바위(제거)
        var pitBoard = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        pitBoard.Cells[StageData.GetIndex(Front, 1, 2)] = Tree;
        pitBoard.Mobile[StageData.GetIndex(Front, 1, 2)] = true;
        pitBoard.Cells[StageData.GetIndex(Front, 2, 2)] = Pit;
        pitBoard.Cells[StageData.GetIndex(Front, 2, 3)] = Ice;
        pitBoard.Cells[StageData.GetIndex(Front, 2, 1)] = Rock;

        var pitNext = pitBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(pitNext);
        Assert.AreEqual(Empty, pitNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Empty, pitNext.Cells[StageData.GetIndex(Front, 2, 1)]);

        // 바위 + 바위가시 확산: 북쪽 비이동 바위(2차 확산), 동쪽 비이동 얼음(물), 남쪽 비이동 나무(풀)
        var spikeBoard = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        spikeBoard.Cells[StageData.GetIndex(Front, 1, 2)] = Rock;
        spikeBoard.Mobile[StageData.GetIndex(Front, 1, 2)] = true;
        spikeBoard.Cells[StageData.GetIndex(Front, 2, 2)] = Spikes;
        spikeBoard.Cells[StageData.GetIndex(Front, 2, 3)] = Rock;
        spikeBoard.Cells[StageData.GetIndex(Front, 3, 2)] = Ice;
        spikeBoard.Cells[StageData.GetIndex(Front, 2, 1)] = Tree;

        var spikeNext = spikeBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(spikeNext);
        Assert.AreEqual(Spikes, spikeNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Spikes, spikeNext.Cells[StageData.GetIndex(Front, 2, 4)]);
        Assert.AreEqual(Water, spikeNext.Cells[StageData.GetIndex(Front, 3, 2)]);
        Assert.AreEqual(Grass, spikeNext.Cells[StageData.GetIndex(Front, 2, 1)]);
    }

    /// <summary>물 반응으로 추가 생성된 얼음·나무가 기존 함정과 만나 연쇄 반응하는지 확인합니다.</summary>
    [Test]
    public void ObstacleGenerationTriggersTrapChainReactions()
    {
        // 물 + 얼음 → 북쪽 물웅덩이(4방향 확산 → 중심 얼음까지 연쇄 물웅덩이 확산)
        var icePuddle = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        icePuddle.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        icePuddle.Cells[StageData.GetIndex(Front, 2, 2)] = Ice;
        icePuddle.Cells[StageData.GetIndex(Front, 2, 3)] = Puddle;

        var icePuddleNext = icePuddle.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(icePuddleNext);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 2, 4)]);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 1, 3)]);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 3, 3)]);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 2, 2)]);
        Assert.AreEqual(Puddle, icePuddleNext.Cells[StageData.GetIndex(Front, 3, 2)]);

        // 물 + 얼음 → 북쪽 불구덩이(제거), 남쪽 바위가시(물 원소 생성)
        var iceTraps = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        iceTraps.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        iceTraps.Cells[StageData.GetIndex(Front, 2, 2)] = Ice;
        iceTraps.Cells[StageData.GetIndex(Front, 2, 3)] = Pit;
        iceTraps.Cells[StageData.GetIndex(Front, 2, 1)] = Spikes;

        var iceTrapsNext = iceTraps.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(iceTrapsNext);
        Assert.AreEqual(Empty, iceTrapsNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Water, iceTrapsNext.Cells[StageData.GetIndex(Front, 2, 1)]);

        // 물 + 나무 → 동쪽 불구덩이(4방향 확산 → 중심 나무까지 연쇄 불구덩이 확산)
        var treeBoard = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        treeBoard.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        treeBoard.Cells[StageData.GetIndex(Front, 2, 2)] = Tree;
        treeBoard.Cells[StageData.GetIndex(Front, 3, 2)] = Pit;

        var treeNext = treeBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(treeNext);
        Assert.AreEqual(Pit, treeNext.Cells[StageData.GetIndex(Front, 3, 2)]);
        Assert.AreEqual(Pit, treeNext.Cells[StageData.GetIndex(Front, 4, 2)]);
        Assert.AreEqual(Pit, treeNext.Cells[StageData.GetIndex(Front, 3, 3)]);
        Assert.AreEqual(Pit, treeNext.Cells[StageData.GetIndex(Front, 3, 1)]);
        Assert.AreEqual(Pit, treeNext.Cells[StageData.GetIndex(Front, 2, 2)]);
    }

    /// <summary>추가 생성된 신규 장애물이 연결된 구멍에 닿으면 비이동 상태로 반대편 이동하는지 확인합니다.</summary>
    [Test]
    public void ObstacleGenerationIntoConnectedHoleTeleportsWithoutMobility()
    {
        int hole = StageData.GetIndex(Front, 2, 3);
        int opposite = CubeTopology.GetOppositeIndex(hole);
        var board = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        board.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        board.Cells[StageData.GetIndex(Front, 2, 2)] = Ice;
        board.Cells[hole] = Hole;
        board.Cells[opposite] = Hole;

        var next = board.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(next);
        Assert.AreEqual(Empty, next.Cells[hole]);
        Assert.AreEqual(Ice, next.Cells[opposite]);
        Assert.IsFalse(next.Mobile[opposite]);
        Assert.AreEqual(Ice, next.Cells[StageData.GetIndex(Front, 2, 1)]);

        // 반대편 구멍이 없는 미연결 구멍은 생성을 차단하고 반대쪽 유효 칸만 처리합니다.
        board.Cells[opposite] = Empty;
        var partial = board.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(partial);
        Assert.AreEqual(Hole, partial.Cells[hole]);
        Assert.AreEqual(Empty, partial.Cells[opposite]);
        Assert.AreEqual(Ice, partial.Cells[StageData.GetIndex(Front, 2, 1)]);
    }

    /// <summary>연쇄 확산의 모든 자식 칸이 막히면 해당 연쇄만 실패하고 이동 가능 상태를 포함해 복원하는지 확인합니다.</summary>
    [Test]
    public void BlockedChainedSpreadRollsBackAndPreservesMobileFlag()
    {
        // 부분 실패: 남쪽 이동 가능 나무의 나머지 3방향이 모두 벽이면 나무만 복원하고 북·동·서는 유지합니다.
        var partial = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        partial.Cells[StageData.GetIndex(Front, 1, 2)] = Tree;
        partial.Mobile[StageData.GetIndex(Front, 1, 2)] = true;
        partial.Cells[StageData.GetIndex(Front, 2, 2)] = Pit;
        int chainedTree = StageData.GetIndex(Front, 2, 1);
        partial.Cells[chainedTree] = Tree;
        partial.Mobile[chainedTree] = true;
        partial.Cells[StageData.GetIndex(Front, 1, 1)] = Fixed;
        partial.Cells[StageData.GetIndex(Front, 3, 1)] = Fixed;
        partial.Cells[StageData.GetIndex(Front, 2, 0)] = Fixed;

        var partialNext = partial.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(partialNext);
        Assert.AreEqual(Tree, partialNext.Cells[chainedTree]);
        Assert.IsTrue(partialNext.Mobile[chainedTree]);
        Assert.AreEqual(Pit, partialNext.Cells[StageData.GetIndex(Front, 2, 3)]);

        // 전체 실패: 최초 확산의 유일한 후보였던 연쇄 확산까지 모두 막히면 최초 밀기 자체가 실패합니다.
        var total = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        total.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        total.Cells[StageData.GetIndex(Front, 2, 2)] = Ice;
        total.Cells[StageData.GetIndex(Front, 2, 1)] = Fixed;
        total.Cells[StageData.GetIndex(Front, 2, 3)] = Water;
        total.Cells[StageData.GetIndex(Front, 1, 3)] = Fixed;
        total.Cells[StageData.GetIndex(Front, 3, 3)] = Fixed;

        Assert.IsNull(total.Plan(CubeEdge.East, out _));
        Assert.AreEqual(Water, total.Cells[StageData.GetIndex(Front, 1, 2)]);
        Assert.AreEqual(Water, total.Cells[StageData.GetIndex(Front, 2, 3)]);
    }

    /// <summary>동일 웨이브에서 서로 다른 종류가 같은 칸에 충돌하면 해당 칸만 생성 실패하는지 확인합니다.</summary>
    [Test]
    public void DifferentKindWaveConflictBlocksOnlyConflictingTile()
    {
        // 중심 (2,2)에 도착지점을 두어 물웅덩이의 역확산을 막은 상태에서
        // Wave3에 (3,2)로 Ice와 Puddle이 동시에 도착하면 (3,2)만 생성 실패해야 합니다.
        var conflict = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        conflict.Goals[StageData.GetIndex(Front, 2, 2)] = true;
        conflict.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        conflict.Cells[StageData.GetIndex(Front, 2, 2)] = Ice;
        conflict.Cells[StageData.GetIndex(Front, 2, 3)] = Water;
        conflict.Cells[StageData.GetIndex(Front, 3, 3)] = Water;
        conflict.Cells[StageData.GetIndex(Front, 2, 1)] = Puddle;
        conflict.Cells[StageData.GetIndex(Front, 3, 1)] = Ice;

        var next = conflict.Plan(CubeEdge.East, out _);

        Assert.IsNotNull(next);
        Assert.AreEqual(Empty, next.Cells[StageData.GetIndex(Front, 3, 2)]);
        Assert.AreEqual(Ice, next.Cells[StageData.GetIndex(Front, 3, 4)]);
        Assert.AreEqual(Puddle, next.Cells[StageData.GetIndex(Front, 4, 1)]);
        Assert.AreEqual(Puddle, next.Cells[StageData.GetIndex(Front, 3, 0)]);
    }

    /// <summary>면 경계를 넘어간 함정 확산이 인접면의 비이동 장애물과 연쇄 반응하는지 확인합니다.</summary>
    [Test]
    public void ChainedSpreadCrossesCubeEdgeIntoAdjacentFace()
    {
        var board = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 0) };
        board.Cells[StageData.GetIndex(Front, 1, 0)] = Tree;
        board.Mobile[StageData.GetIndex(Front, 1, 0)] = true;
        board.Cells[StageData.GetIndex(Front, 2, 0)] = Pit;
        // Front (2,0)에서 남쪽으로 넘어가면 Bottom (2,4)입니다.
        int bottomTree = StageData.GetIndex(Bottom, 2, 4);
        board.Cells[bottomTree] = Tree;

        var next = board.Plan(CubeEdge.East, out _);

        Assert.IsNotNull(next);
        Assert.AreEqual(Pit, next.Cells[bottomTree]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Bottom, 1, 4)]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Bottom, 3, 4)]);
        Assert.AreEqual(Pit, next.Cells[StageData.GetIndex(Bottom, 2, 3)]);
    }

    /// <summary>물+나무 직접 넉백과 면 경계 넉백 시 출발·도착 칸과 밀려남 방향이 기록되는지 확인합니다.</summary>
    [Test]
    public void ObstacleGenerationRecordsKnockbackPlanAndCrossFaceTransition()
    {
        // 같은 면 넉백: (1,2) 물 -> (2,2) 나무를 동쪽으로 밀면 (1,2)에서 (0,2)로 서쪽 넉백
        var flat = new InteractionBoard { Player = StageData.GetIndex(Front, 0, 2) };
        flat.Cells[StageData.GetIndex(Front, 1, 2)] = Water;
        flat.Cells[StageData.GetIndex(Front, 2, 2)] = Tree;

        var flatNext = flat.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(flatNext);
        Assert.IsTrue(flatNext.HasKnockback);
        Assert.AreEqual(StageData.GetIndex(Front, 1, 2), flatNext.Knockback.Start);
        Assert.AreEqual(StageData.GetIndex(Front, 0, 2), flatNext.Knockback.Target);
        Assert.IsFalse(flatNext.Knockback.ChangesFace);
        Assert.AreEqual(CubeEdge.West, flatNext.KnockbackDirection);

        // 면 경계 넉백: Left (4,2)에서 Front (0,2) 물 -> Front (1,2) 나무로 밀면 Front (0,2)에서 Left (4,2)로 복귀 넉백
        var edge = new InteractionBoard { Player = StageData.GetIndex(Left, 4, 2) };
        edge.Cells[StageData.GetIndex(Front, 0, 2)] = Water;
        edge.Cells[StageData.GetIndex(Front, 1, 2)] = Tree;

        var edgeNext = edge.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(edgeNext);
        Assert.IsTrue(edgeNext.HasKnockback);
        Assert.IsTrue(edgeNext.Knockback.ChangesFace);
        Assert.AreEqual(StageData.GetIndex(Front, 0, 2), edgeNext.Knockback.Start);
        Assert.AreEqual(StageData.GetIndex(Left, 4, 2), edgeNext.Knockback.Target);
        Assert.AreEqual(CubeEdge.West, edgeNext.KnockbackDirection);
    }

    /// <summary>이동 가능한 장애물을 상호작용 가능 원소로 밀면 반응하고, 바람 및 비상호작용 원소는 차단되는지 확인합니다.</summary>
    [Test]
    public void MobileObstacleIntoInteractableItemResolvesAndBlocksInvalidOrWind()
    {
        int player = StageData.GetIndex(Front, 0, 2);
        int mover = StageData.GetIndex(Front, 1, 2);
        int target = StageData.GetIndex(Front, 2, 2);

        void ExpectSuccess(InteractionPiece obstacle, InteractionPiece item, InteractionPiece expected)
        {
            var board = new InteractionBoard { Player = player };
            board.Cells[mover] = obstacle;
            board.Mobile[mover] = true;
            board.Cells[target] = item;
            var next = board.Plan(CubeEdge.East, out _);
            Assert.IsNotNull(next, $"{obstacle} -> {item} 성공해야 함");
            Assert.AreEqual(mover, next.Player);
            Assert.AreEqual(Empty, next.Cells[mover]);
            Assert.AreEqual(expected, next.Cells[target]);
            Assert.IsFalse(next.Mobile[target]);
        }

        void ExpectBlocked(InteractionPiece obstacle, InteractionPiece item)
        {
            var board = new InteractionBoard { Player = player };
            board.Cells[mover] = obstacle;
            board.Mobile[mover] = true;
            board.Cells[target] = item;
            Assert.IsNull(board.Plan(CubeEdge.East, out _), $"{obstacle} -> {item} 차단되어야 함");
        }

        ExpectSuccess(Ice, Fire, Puddle);
        ExpectSuccess(Tree, Fire, Pit);
        ExpectSuccess(Tree, Dirt, Grass);
        ExpectSuccess(Rock, Grass, Empty);

        // 이미 이동 가능한 장애물은 바람 원소 및 상호작용 불가 원소로 밀 수 없습니다.
        foreach (var obstacle in new[] { Ice, Tree, Rock }) ExpectBlocked(obstacle, Wind);
        ExpectBlocked(Ice, Dirt);
        ExpectBlocked(Ice, Grass);
        ExpectBlocked(Tree, Grass);
        ExpectBlocked(Rock, Fire);
        ExpectBlocked(Rock, Water);
        ExpectBlocked(Rock, Dirt);
    }

    /// <summary>이동 가능 얼음·나무를 물 원소로 밀면 중심 장애물만 이동 가능 상태를 유지하고 신규 생성물은 비이동인지 확인합니다.</summary>
    [Test]
    public void MobileObstacleIntoWaterPreservesCenterMobilityAndSpawnsStatic()
    {
        int player = StageData.GetIndex(Front, 0, 2);
        int mover = StageData.GetIndex(Front, 1, 2);
        int water = StageData.GetIndex(Front, 2, 2);

        // 이동 가능 얼음 -> 물: 중심 얼음 Mobile=true 유지, 좌우(북/남) 신규 얼음은 Mobile=false
        var iceBoard = new InteractionBoard { Player = player };
        iceBoard.Cells[mover] = Ice;
        iceBoard.Mobile[mover] = true;
        iceBoard.Cells[water] = Water;
        var iceNext = iceBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(iceNext);
        Assert.AreEqual(mover, iceNext.Player);
        Assert.AreEqual(Ice, iceNext.Cells[water]);
        Assert.IsTrue(iceNext.Mobile[water]);
        Assert.AreEqual(Ice, iceNext.Cells[StageData.GetIndex(Front, 2, 3)]);
        Assert.IsFalse(iceNext.Mobile[StageData.GetIndex(Front, 2, 3)]);
        Assert.AreEqual(Ice, iceNext.Cells[StageData.GetIndex(Front, 2, 1)]);
        Assert.IsFalse(iceNext.Mobile[StageData.GetIndex(Front, 2, 1)]);

        // 좌우 생성이 모두 막히면 물 원소로 진입 자체가 실패해야 합니다.
        iceBoard.Cells[StageData.GetIndex(Front, 2, 3)] = Fixed;
        iceBoard.Cells[StageData.GetIndex(Front, 2, 1)] = Fixed;
        Assert.IsNull(iceBoard.Plan(CubeEdge.East, out _));

        // 이동 가능 나무 -> 물: 중심 나무 Mobile=true 유지, 앞뒤 신규 나무는 Mobile=false + 뒤쪽 생성으로 플레이어 넉백
        var treeBoard = new InteractionBoard { Player = player };
        treeBoard.Cells[mover] = Tree;
        treeBoard.Mobile[mover] = true;
        treeBoard.Cells[water] = Water;
        var treeNext = treeBoard.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(treeNext);
        Assert.AreEqual(Tree, treeNext.Cells[water]);
        Assert.IsTrue(treeNext.Mobile[water]);
        Assert.AreEqual(Tree, treeNext.Cells[StageData.GetIndex(Front, 3, 2)]);
        Assert.IsFalse(treeNext.Mobile[StageData.GetIndex(Front, 3, 2)]);
        Assert.AreEqual(Tree, treeNext.Cells[mover]);
        Assert.IsFalse(treeNext.Mobile[mover]);
        Assert.IsTrue(treeNext.HasKnockback);
        Assert.AreEqual(player, treeNext.Player);
    }

    #endregion
}
