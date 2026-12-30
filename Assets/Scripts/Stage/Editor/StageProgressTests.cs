using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>빌드용 스테이지와 임시 카탈로그로 ID 조회 및 순차 해금을 검증합니다.</summary>
public sealed class StageProgressTests
{
    #region Constants and Fields

    // 실제 에셋을 수정하지 않도록 테스트마다 목록을 복제합니다.
    private StageCatalog _catalog;

    #endregion

    #region Public Methods

    /// <summary>빌드에 사용될 스테이지 참조를 재사용합니다.</summary>
    [SetUp]
    public void SetUp()
    {
        var source = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        Assert.IsNotNull(source);
        _catalog = UnityEngine.Object.Instantiate(source);
    }

    /// <summary>테스트에서만 사용하는 복제본을 정리합니다.</summary>
    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

    /// <summary>현재 빌드의 10개 ID가 원본과 정확히 연결되고 첫 항목만 열리는지 검사합니다.</summary>
    [Test]
    public void NewGameOpensOnlyFirstStage()
    {
        var progress = new StageProgressService(_catalog);
        Assert.AreEqual(10, _catalog.Stages.Count);
        for (int i = 0; i < _catalog.Stages.Count; i++)
        {
            string id = $"STAGE-{i + 1:00}";
            Assert.AreSame(_catalog.Stages[i], _catalog.Find(id));
            Assert.AreEqual(i == 0, progress.CanEnter(id));
        }
    }

    /// <summary>잠긴 항목이나 알 수 없는 ID로 진행을 건너뛸 수 없는지 확인합니다.</summary>
    /// <param name="id">입장할 수 없는 요청 값입니다.</param>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("STAGE-99")]
    [TestCase("STAGE-02")]
    public void RejectsUnavailableStages(string id)
    {
        var progress = new StageProgressService(_catalog);
        Assert.IsFalse(progress.CanEnter(id));
        Assert.IsFalse(progress.TryClear(id));
        Assert.IsFalse(progress.CanEnter("STAGE-03"));
        Assert.AreEqual(StageProgressState.Unlocked, progress.GetState("STAGE-01"));
    }

    /// <summary>마지막까지 한 번에 하나씩 열리고 재클리어로 상태가 바뀌지 않는지 확인합니다.</summary>
    [Test]
    public void ClearsInOrderWithoutSkippingOrWrapping()
    {
        var progress = new StageProgressService(_catalog);
        for (int i = 0; i < _catalog.Stages.Count; i++)
        {
            string id = _catalog.Stages[i].StageId;
            Assert.IsTrue(progress.TryClear(id));
            Assert.IsFalse(progress.TryClear("STAGE-01"));
            Assert.IsTrue(progress.CanEnter(id));
            for (int j = 0; j < _catalog.Stages.Count; j++)
            {
                var expected = j <= i ? StageProgressState.Cleared :
                    j == i + 1 ? StageProgressState.Unlocked : StageProgressState.Locked;
                Assert.AreEqual(expected, progress.GetState(_catalog.Stages[j].StageId));
            }
        }
        Assert.IsNull(_catalog.GetNext("STAGE-10"));
        Assert.IsNull(_catalog.GetNext("STAGE-99"));
    }

    /// <summary>고정 ID의 숫자와 실제 해금 순서를 분리했는지 확인합니다.</summary>
    [Test]
    public void UsesCatalogOrderAfterReordering()
    {
        var copy = new SerializedObject(_catalog);
        copy.FindProperty("_stages").MoveArrayElement(9, 1);
        copy.ApplyModifiedPropertiesWithoutUndo();
        var progress = new StageProgressService(_catalog);
        Assert.IsTrue(progress.TryClear("STAGE-01"));
        Assert.IsTrue(progress.CanEnter("STAGE-10"));
        Assert.IsFalse(progress.CanEnter("STAGE-02"));
    }

    /// <summary>목록 누락과 참조 누락, ID 중복을 시작 전에 차단합니다.</summary>
    [Test]
    public void RejectsInvalidCatalogs()
    {
        var copy = new SerializedObject(_catalog);
        var list = copy.FindProperty("_stages");
        list.GetArrayElementAtIndex(1).objectReferenceValue = _catalog.Stages[0];
        copy.ApplyModifiedPropertiesWithoutUndo();
        Assert.Throws<ArgumentException>(() => new StageProgressService(_catalog));
        list.GetArrayElementAtIndex(1).objectReferenceValue = null;
        copy.ApplyModifiedPropertiesWithoutUndo();
        Assert.IsFalse(_catalog.Validate(out _));
        list.ClearArray();
        copy.ApplyModifiedPropertiesWithoutUndo();
        Assert.IsFalse(_catalog.Validate(out _));
    }

    #endregion
}
