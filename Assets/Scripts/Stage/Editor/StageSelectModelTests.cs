using NUnit.Framework;
using UnityEditor;

/// <summary>스테이지 선택 화면의 해금 필터링, 초기 포커스와 경계 이동 규칙을 검증합니다.</summary>
public sealed class StageSelectModelTests
{
    #region Constants and Fields

    // 실제 10개 스테이지 순서가 들어 있는 빌드용 카탈로그입니다.
    private StageCatalog _catalog;

    #endregion

    #region Public Methods

    /// <summary>테스트마다 실제 카탈로그 에셋을 조회합니다.</summary>
    [SetUp]
    public void SetUp()
    {
        _catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        Assert.IsNotNull(_catalog);
    }

    /// <summary>신규 시작 시 STAGE-01만 표시되고 좌우 이동이 비활성화되는지 확인합니다.</summary>
    [Test]
    public void NewGameShowsOnlyFirstStageAndDisablesNavigation()
    {
        var progress = new StageProgressService(_catalog);
        var model = new StageSelectModel(_catalog, progress.GetState);

        Assert.AreEqual(1, model.VisibleCount);
        Assert.AreEqual(0, model.CurrentIndex);
        Assert.AreEqual("STAGE-01", model.CurrentStage.StageId);
        Assert.IsFalse(model.IsCurrentCleared);
        Assert.IsFalse(model.CanMovePrevious);
        Assert.IsFalse(model.CanMoveNext);
        Assert.IsFalse(model.MovePrevious());
        Assert.IsFalse(model.MoveNext());
        Assert.IsFalse(model.SelectById("STAGE-02"));
    }

    /// <summary>클리어 기록이 있으면 아직 클리어하지 않은 최신 해금 스테이지를 기본 선택하는지 확인합니다.</summary>
    [Test]
    public void FocusesLatestUnlockedStageAndRespectsBounds()
    {
        var progress = new StageProgressService(_catalog);
        Assert.IsTrue(progress.TryClear("STAGE-01"));
        Assert.IsTrue(progress.TryClear("STAGE-02"));
        Assert.IsTrue(progress.TryClear("STAGE-03"));

        var model = new StageSelectModel(_catalog, progress.GetState);

        Assert.AreEqual(4, model.VisibleCount);
        Assert.AreEqual(3, model.CurrentIndex);
        Assert.AreEqual("STAGE-04", model.CurrentStage.StageId);
        Assert.IsFalse(model.IsCurrentCleared);
        Assert.IsTrue(model.CanMovePrevious);
        Assert.IsFalse(model.CanMoveNext);

        Assert.IsTrue(model.MovePrevious());
        Assert.AreEqual("STAGE-03", model.CurrentStage.StageId);
        Assert.IsTrue(model.IsCurrentCleared);
        Assert.IsTrue(model.CanMovePrevious);
        Assert.IsTrue(model.CanMoveNext);

        Assert.IsTrue(model.SelectById("STAGE-01"));
        Assert.AreEqual(0, model.CurrentIndex);
        Assert.IsFalse(model.CanMovePrevious);
        Assert.IsFalse(model.MovePrevious());
        Assert.IsFalse(model.SelectById("STAGE-05"));
    }

    /// <summary>전체 10개 스테이지를 클리어하면 마지막 스테이지를 클리어 상태로 선택하는지 확인합니다.</summary>
    [Test]
    public void AllClearedFocusesLastStageAsCleared()
    {
        var progress = new StageProgressService(_catalog);
        foreach (var stage in _catalog.Stages)
            Assert.IsTrue(progress.TryClear(stage.StageId));

        var model = new StageSelectModel(_catalog, progress.GetState);

        Assert.AreEqual(_catalog.Stages.Count, model.VisibleCount);
        Assert.AreEqual(_catalog.Stages.Count - 1, model.CurrentIndex);
        Assert.AreEqual("STAGE-10", model.CurrentStage.StageId);
        Assert.IsTrue(model.IsCurrentCleared);
        Assert.IsTrue(model.CanMovePrevious);
        Assert.IsFalse(model.CanMoveNext);
    }

    #endregion
}
