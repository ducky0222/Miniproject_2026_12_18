using System.Linq;
using NUnit.Framework;
using static InteractionPiece;
using static InteractionEventKind;

/// <summary>실제 이동 계획에서 확정한 반응의 내용과 재생 순서를 검사합니다.</summary>
public sealed class InteractionEventTests
{
    #region Private Methods

    private static int At(int x, int y = 2) => StageData.GetIndex(FaceType.Front, x, y);

    private static InteractionBoard Setup(InteractionPiece source, InteractionPiece target)
    {
        var board = new InteractionBoard { Player = At(0) };
        board.Cells[At(1)] = source;
        board.Mobile[At(1)] = !InteractionBoard.IsItem(source);
        board.Cells[At(2)] = target;
        if (target == Hole) board.Cells[CubeTopology.GetOppositeIndex(At(2))] = Hole;
        return board;
    }

    #endregion

    #region Public Methods

    [TestCase(Fire, Tree, Pit)]
    [TestCase(Fire, Ice, Puddle)]
    [TestCase(Fire, Puddle, Water)]
    [TestCase(Fire, Hole, Pit)]
    [TestCase(Water, Hole, Puddle)]
    [TestCase(Water, Pit, Dirt)]
    [TestCase(Dirt, Hole, Empty)]
    [TestCase(Dirt, Tree, Grass)]
    [TestCase(Dirt, Spikes, Rock)]
    [TestCase(Grass, Rock, Empty)]
    [TestCase(Grass, Puddle, Tree)]
    [TestCase(Grass, Pit, Fire)]
    [TestCase(Ice, Pit, Empty)]
    [TestCase(Ice, Spikes, Water)]
    [TestCase(Tree, Spikes, Grass)]
    [TestCase(Tree, Puddle, Grass)]
    [TestCase(Rock, Pit, Empty)]
    [TestCase(Rock, Puddle, Empty)]
    public void DirectReactionRecordsBothParticipants(object incoming, object before, object after)
    {
        var piece = (InteractionPiece)incoming;
        var target = (InteractionPiece)before;
        var result = (InteractionPiece)after;
        var board = Setup(piece, target);
        var next = board.Plan(CubeEdge.East, out _);
        var events = next.Events;
        int index = InteractionBoard.IsItem(piece) ? 1 : 0;
        Assert.AreEqual(index + (target == Hole ? 2 : 1), events.Count);
        if (index == 1) Assert.AreEqual(ConsumeItem, events[0].Kind);
        var hit = events[index];
        Assert.AreEqual((0, At(1), At(2), CubeEdge.East), (hit.Wave, hit.SourceTile, hit.Tile, hit.Direction));
        Assert.AreEqual((piece, target, result), (hit.SourcePiece, hit.BeforePiece, hit.AfterPiece));
        Assert.AreEqual(result == Empty ? Remove : Transform, hit.Kind);
        if (target == Hole)
            Assert.AreEqual((Remove, CubeTopology.GetOppositeIndex(At(2))), (events[^1].Kind, events[^1].Tile));
        Assert.IsEmpty(board.Events);
    }

    [Test]
    public void LastPushedItemIsConsumedAndNextStepStartsClean()
    {
        var board = Setup(Water, Fire);
        board.Cells[At(3)] = Tree;
        var next = board.Plan(CubeEdge.East, out _);
        Assert.AreEqual((ConsumeItem, At(2), Fire), (next.Events[0].Kind, next.Events[0].SourceTile, next.Events[0].SourcePiece));
        Assert.IsEmpty(next.Plan(CubeEdge.West, out _).Events);
        Assert.AreEqual(2, next.Events.Count);
    }

    [Test]
    public void WindRecordsOnlySuccessfulActivation()
    {
        foreach (var target in new[] { Tree, Ice, Rock })
        {
            var board = Setup(Wind, target);
            var next = board.Plan(CubeEdge.East, out _);
            CollectionAssert.AreEqual(new[] { ConsumeItem, SetMobile }, next.Events.Select(e => e.Kind));
            board.Mobile[At(2)] = true;
            Assert.IsNull(board.Plan(CubeEdge.East, out _));
            Assert.IsEmpty(board.Events);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FallPairsEntryAndExit(bool direct)
    {
        var board = direct ? Setup(Ice, Hole) : Setup(Water, Ice);
        int entry = direct ? At(2) : At(2, 3);
        int exit = CubeTopology.GetOppositeIndex(entry);
        board.Cells[entry] = board.Cells[exit] = Hole;
        var events = board.Plan(CubeEdge.East, out _).Events;
        var fall = events.Single(e => e.Kind == HoleFall);
        var arrival = events.Single(e => e.Kind == HoleArrive);
        Assert.AreEqual((direct ? 0 : 1, entry, Empty), (fall.Wave, fall.Tile, fall.AfterPiece));
        Assert.AreEqual((fall.Wave, entry, exit, Ice), (arrival.Wave, arrival.SourceTile, arrival.Tile, arrival.AfterPiece));
    }

    [Test]
    public void Stage02SpreadRetainsWaveOrderAndOrigin()
    {
        var board = Setup(Tree, Pit);
        board.Cells[At(2, 1)] = Tree;
        board.Cells[At(3)] = Grass;
        var events = board.Plan(CubeEdge.East, out _).Events;
        CollectionAssert.AreEqual(new[] { 0, 1, 1, 1, 1, 1, 2, 2, 2 }, events.Select(e => e.Wave));
        Assert.AreEqual(Spread, events[0].Kind);
        Assert.AreEqual(Spread, events.Single(e => e.Tile == At(2, 1)).Kind);
        Assert.IsTrue(events.Where(e => e.Wave == 2).All(e => e.SourceTile == At(2, 1) && e.Kind == Spawn));
        CollectionAssert.AreEqual(new[] { ConsumeItem, Transform }, events.Where(e => e.Tile == At(3)).Select(e => e.Kind));
    }

    [Test]
    public void MergedSpreadProducesOneSpawn()
    {
        var board = Setup(Tree, Pit);
        board.Cells[At(2, 3)] = board.Cells[At(3)] = Tree;
        var events = board.Plan(CubeEdge.East, out _).Events;
        Assert.AreEqual(Spawn, events.Single(e => e.Tile == At(3, 3)).Kind);
        Assert.AreEqual(2, events.Count(e => e.Wave == 1 && e.Kind == Spread));
    }

    [Test]
    public void ConflictingSpreadsSkipOnlyContestedTile()
    {
        var board = Setup(Water, Ice);
        board.Goals[At(2)] = true;
        board.Cells[At(2, 3)] = board.Cells[At(3, 3)] = Water;
        board.Cells[At(2, 1)] = Puddle;
        board.Cells[At(3, 1)] = Ice;
        var events = board.Plan(CubeEdge.East, out _).Events;
        Assert.IsFalse(events.Any(e => e.Tile == At(3)));
        Assert.IsTrue(events.Any(e => e.Wave == 3 && e.AfterPiece == Ice));
        Assert.IsTrue(events.Any(e => e.Wave == 3 && e.AfterPiece == Puddle));
    }

    [Test]
    public void FailedBranchDiscardsConsumptionAndSpreadTogether()
    {
        var board = Setup(Water, Ice);
        board.Cells[At(2, 3)] = Water;
        // 북쪽으로 유입된 얼음은 진행 방향의 좌우인 서쪽과 동쪽으로 퍼집니다.
        board.Cells[At(1, 3)] = board.Cells[At(3, 3)] = Fixed;
        board.Cells[At(2, 1)] = Wind;
        var events = board.Plan(CubeEdge.East, out _).Events;
        CollectionAssert.AreEqual(new[] { ConsumeItem, Spread, ConsumeItem, Transform, SetMobile },
            events.Select(e => e.Kind));
        Assert.IsFalse(events.Any(e => e.Tile == At(2, 3)));
        board.Cells[At(2, 1)] = Fixed;
        Assert.IsNull(board.Plan(CubeEdge.East, out _));
        Assert.IsEmpty(board.Events);
    }

    /// <summary>이동 가능 장애물을 원소로 밀 때 원소 소모와 결과 또는 확산 이벤트가 기록되는지 확인합니다.</summary>
    [TestCase(Ice, Fire, Puddle)]
    [TestCase(Tree, Fire, Pit)]
    [TestCase(Tree, Dirt, Grass)]
    [TestCase(Rock, Grass, Empty)]
    public void ReverseObstacleIntoItemRecordsConsumptionAndResult(object incoming, object before, object after)
    {
        var piece = (InteractionPiece)incoming;
        var target = (InteractionPiece)before;
        var result = (InteractionPiece)after;
        var board = Setup(piece, target);
        var next = board.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(next);
        Assert.AreEqual(2, next.Events.Count);
        Assert.AreEqual(ConsumeItem, next.Events[0].Kind);
        var hit = next.Events[1];
        Assert.AreEqual((0, At(1), At(2), CubeEdge.East), (hit.Wave, hit.SourceTile, hit.Tile, hit.Direction));
        Assert.AreEqual((piece, target, result), (hit.SourcePiece, hit.BeforePiece, hit.AfterPiece));
        Assert.AreEqual(result == Empty ? Remove : Transform, hit.Kind);
    }

    #endregion
}
