using System.Linq;
using NUnit.Framework;
using static InteractionPiece;
using static MapObjectAnimationType;

/// <summary>실제 반응 로그에서 대상별 퇴장, 구멍 중간 단계, 결과 등장을 확인합니다.</summary>
public sealed class InteractionVisualResolverTests
{
    #region Public Methods

    /// <summary>기존 예제 29개의 최초 충돌을 종류별로 검사합니다.</summary>
    /// <param name="number">0부터 시작하는 예제 번호입니다.</param>
    /// <param name="source">밀린 물체의 퇴장 방식입니다.</param>
    /// <param name="target">기존 칸의 퇴장 방식입니다.</param>
    /// <param name="hole">중간 구멍 표시 방식입니다.</param>
    /// <param name="enter">결과물의 등장 방식입니다.</param>
    [TestCase(0, ConsumeItem, Melt, null, null)]
    [TestCase(1, ConsumeItem, Burn, null, Fill)]
    [TestCase(2, ConsumeItem, null, null, null)]
    [TestCase(3, ConsumeItem, null, null, null)]
    [TestCase(4, ConsumeItem, Condense, null, null)]
    [TestCase(5, ConsumeItem, Break, null, null)]
    [TestCase(6, ConsumeItem, null, null, null)]
    [TestCase(7, ConsumeItem, null, null, null)]
    [TestCase(8, ConsumeItem, null, null, null)]
    [TestCase(9, ConsumeItem, null, null, Fill)]
    [TestCase(10, ConsumeItem, null, null, Fill)]
    [TestCase(11, ConsumeItem, null, Fade, null)]
    [TestCase(12, ConsumeItem, Fade, null, Spawn)]
    [TestCase(13, ConsumeItem, Fade, null, Spawn)]
    [TestCase(14, ConsumeItem, Fade, null, Spawn)]
    [TestCase(15, ConsumeItem, Fade, null, Grow)]
    [TestCase(16, ConsumeItem, Fade, null, Spawn)]
    [TestCase(17, HoleFall, null, Fade, null)]
    [TestCase(18, Sink, null, null, null)]
    [TestCase(19, Sink, Fade, null, null)]
    [TestCase(20, BreakToWater, Fade, null, null)]
    [TestCase(21, HoleFall, null, Fade, null)]
    [TestCase(22, Condense, Fade, null, null)]
    [TestCase(23, Burn, null, null, null)]
    [TestCase(24, BreakToGrass, Fade, null, null)]
    [TestCase(25, HoleFall, null, Fade, null)]
    [TestCase(26, Sink, Fade, null, null)]
    [TestCase(27, Sink, Fade, null, null)]
    [TestCase(28, Break, null, null, null)]
    public void DirectReaction(int number, object source, object target, object hole, object enter)
    {
        var board = InteractionExamples.Create(number);
        if (number >= 17) board = board.Plan(CubeEdge.East, out _);
        var result = board.Plan(CubeEdge.East, out _);
        var hit = result.Events.Single(e => e.Wave == 0 && e.Tile == 13 && InteractionVisualResolver.ChangesTile(e));
        Assert.AreEqual(source, InteractionVisualResolver.Exit(hit, hit.SourcePiece));
        Assert.AreEqual(target, InteractionVisualResolver.Exit(hit, hit.BeforePiece));
        Assert.AreEqual(hole, InteractionVisualResolver.HoleStage(hit));
        Assert.AreEqual(enter, InteractionVisualResolver.Enter(hit));
        if (number is 9 or 10 or 11)
            Assert.AreEqual(number == 11 ? 1 : 0, result.Events.Count(e => InteractionVisualResolver.HoleStage(e) == Fade));
    }

    /// <summary>확산으로 생기는 함정은 같은 종류의 채우기를 재생합니다.</summary>
    [TestCase(18)]
    [TestCase(23)]
    [TestCase(28)]
    public void FourWaySpread(int number)
    {
        var board = InteractionExamples.Create(number).Plan(CubeEdge.East, out _).Plan(CubeEdge.East, out _);
        var hits = board.Events.Where(e => e.Wave == 1).ToArray();
        Assert.AreEqual(4, hits.Length);
        foreach (var hit in hits)
        {
            Assert.IsNull(InteractionVisualResolver.HoleStage(hit));
            Assert.AreEqual(Fill, InteractionVisualResolver.Enter(hit));
        }
    }

    /// <summary>연쇄로 생성된 얼음의 낙하와 반대편 도착은 구멍을 메우지 않습니다.</summary>
    [Test]
    public void ChainFallSkipsHoleFade()
    {
        var board = InteractionExamples.Create(2);
        board.Cells[18] = board.Cells[CubeTopology.GetOppositeIndex(18)] = Hole;
        var hits = board.Plan(CubeEdge.East, out _).Events.Where(e => e.BeforePiece == Hole).ToArray();
        Assert.AreEqual(2, hits.Length);
        foreach (var hit in hits)
        {
            Assert.IsNull(InteractionVisualResolver.HoleStage(hit));
            Assert.IsNull(InteractionVisualResolver.Exit(hit, Hole));
        }
    }

    /// <summary>확산으로 들어온 장애물도 변환의 마지막 그림에서 바로 대기로 넘어갑니다.</summary>
    [TestCase(Ice, Fire, Puddle)]
    [TestCase(Ice, Spikes, Water)]
    [TestCase(Tree, Puddle, Grass)]
    [TestCase(Spikes, Tree, Grass)]
    public void ChainConversionDoesNotSpawnTwice(object source, object before, object result)
    {
        var hit = new InteractionEvent(1, InteractionEventKind.Transform, 12, 13,
            (InteractionPiece)before, (InteractionPiece)source, (InteractionPiece)result, CubeEdge.East);
        Assert.IsNull(InteractionVisualResolver.HoleStage(hit));
        Assert.IsNull(InteractionVisualResolver.Enter(hit));
    }

    /// <summary>불구덩이와 나무의 연쇄는 기존 나무가 타고 나서 함정이 생깁니다.</summary>
    [Test]
    public void ChainBurnsTreeBeforeOpeningPit()
    {
        var board = InteractionExamples.Create(23);
        board.Cells[8] = Tree;
        var result = board.Plan(CubeEdge.East, out _).Plan(CubeEdge.East, out _);
        var hit = result.Events.Single(e => e.Tile == 8);
        Assert.AreEqual(Burn, InteractionVisualResolver.Exit(hit, Tree));
        Assert.IsNull(InteractionVisualResolver.HoleStage(hit));
        Assert.AreEqual(Fill, InteractionVisualResolver.Enter(hit));
    }

    /// <summary>이동 가능 장애물을 원소로 밀었을 때 장애물·원소 퇴장과 결과 등장이 올바르게 매핑되는지 확인합니다.</summary>
    [TestCase(Ice, Fire, Melt, ConsumeItem, null)]
    [TestCase(Tree, Fire, Burn, ConsumeItem, Fill)]
    [TestCase(Tree, Dirt, Condense, ConsumeItem, null)]
    [TestCase(Rock, Grass, Break, ConsumeItem, null)]
    [TestCase(Ice, Water, null, ConsumeItem, null)]
    [TestCase(Tree, Water, null, ConsumeItem, null)]
    public void ReverseObstacleIntoItemVisuals(object obstacle, object item, object sourceExit, object targetExit, object enter)
    {
        var board = new InteractionBoard { Player = StageData.GetIndex(FaceType.Front, 0, 2) };
        board.Cells[StageData.GetIndex(FaceType.Front, 1, 2)] = (InteractionPiece)obstacle;
        board.Mobile[StageData.GetIndex(FaceType.Front, 1, 2)] = true;
        board.Cells[StageData.GetIndex(FaceType.Front, 2, 2)] = (InteractionPiece)item;
        var next = board.Plan(CubeEdge.East, out _);
        Assert.IsNotNull(next);
        var hit = next.Events.Single(e => e.Wave == 0 && e.Tile == StageData.GetIndex(FaceType.Front, 2, 2) &&
            InteractionVisualResolver.ChangesTile(e));
        Assert.AreEqual(sourceExit, InteractionVisualResolver.Exit(hit, hit.SourcePiece));
        Assert.AreEqual(targetExit, InteractionVisualResolver.Exit(hit, hit.BeforePiece));
        Assert.IsNull(InteractionVisualResolver.HoleStage(hit));
        Assert.AreEqual(enter, InteractionVisualResolver.Enter(hit));
    }

    #endregion
}
