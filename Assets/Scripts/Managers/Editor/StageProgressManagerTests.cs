using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>실제 저장 파일과 씬을 변경하지 않고 입장 및 저장 흐름을 확인합니다.</summary>
public sealed class StageProgressManagerTests
{
    #region Constants and Fields

    /// <summary>저장 실패와 재시도를 재현할 메모리 저장소입니다.</summary>
    private sealed class Storage : ISaveRepository
    {
        // 읽기와 쓰기 실패를 같은 조건으로 재현합니다.
        public bool Fail;
        // 중복 저장 여부를 확인합니다.
        public int Writes;

        /// <summary>테스트용 새 기록을 반환합니다.</summary>
        /// <param name="catalog">빌드용 목록입니다.</param>
        /// <returns>초기 진행 기록입니다.</returns>
        public StageProgressService Load(StageCatalog catalog) =>
            Fail ? throw new IOException() : new StageProgressService(catalog);

        /// <summary>저장 요청 횟수를 기록합니다.</summary>
        /// <param name="progress">저장 요청을 받은 진행 기록입니다.</param>
        public void Save(StageProgressService progress)
        {
            Writes++;
            if (Fail) throw new IOException();
        }
    }

    // 각 테스트에서 독립적으로 생성하는 비활성 매니저입니다.
    private StageProgressManager _manager;
    // 실제 에셋을 조회에만 사용합니다.
    private StageCatalog _catalog;
    // 사용자 파일 접근을 방지하는 테스트 저장소입니다.
    private Storage _storage;

    #endregion

    #region Public Methods

    /// <summary>싱글톤 등록 전에 별도 저장소로 검증할 객체를 준비합니다.</summary>
    [SetUp]
    public void SetUp()
    {
        var root = new GameObject("진행도 검증");
        root.SetActive(false);
        _manager = root.AddComponent<StageProgressManager>();
        _catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        _storage = new Storage();
    }

    /// <summary>테스트 객체를 정리합니다.</summary>
    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_manager.gameObject);

    /// <summary>초기화 실패 후 재시도와 중복 초기화 방지를 확인합니다.</summary>
    [Test]
    public void InitializationCanRetry()
    {
        _storage.Fail = true;
        Assert.IsFalse(_manager.TryInitialize(_catalog, _storage));
        Assert.IsFalse(_manager.TrySelectStage("STAGE-01"));
        Assert.IsNotNull(_manager.LastError);
        _storage.Fail = false;
        Assert.IsTrue(_manager.TryInitialize(_catalog, _storage));
        Assert.IsNull(_manager.LastError);
        Assert.IsFalse(_manager.TryInitialize(_catalog, _storage));
    }

    /// <summary>잠금, 중복 소비, 잘못된 맵, 이탈 후 성공 이벤트를 차단합니다.</summary>
    [Test]
    public void EntryRequiresMatchingMap()
    {
        Assert.IsTrue(_manager.TryInitialize(_catalog, _storage));
        Assert.IsFalse(_manager.TrySelectStage("STAGE-02"));
        Assert.IsTrue(_manager.TrySelectStage("STAGE-01"));
        Assert.IsTrue(_manager.TryConsumeSelectedStage(out var stage));
        Assert.IsFalse(_manager.TryConsumeSelectedStage(out _));
        Assert.IsFalse(_manager.TryConfirmEntry(_catalog.Stages[1]));
        Assert.IsFalse(_manager.TryClearCurrentStage(stage));
        Assert.IsTrue(_manager.TryConfirmEntry(stage));
        Assert.IsFalse(_manager.TryClearCurrentStage(_catalog.Stages[1]));
        _manager.LeaveStage();
        Assert.IsFalse(_manager.TryClearCurrentStage(stage));
        Assert.AreEqual(0, _storage.Writes);
    }

    /// <summary>미저장 상태에서는 다음 입장을 차단하고 복구 후 재클리어를 중복 기록하지 않습니다.</summary>
    [Test]
    public void FailedSaveBlocksNextEntryUntilRetry()
    {
        Assert.IsTrue(_manager.TryInitialize(_catalog, _storage));
        Assert.IsTrue(_manager.TrySelectStage("STAGE-01"));
        Assert.IsTrue(_manager.TryConsumeSelectedStage(out var stage));
        Assert.IsTrue(_manager.TryConfirmEntry(stage));
        _storage.Fail = true;
        Assert.IsFalse(_manager.TryClearCurrentStage(stage));
        Assert.IsTrue(_manager.HasUnsavedChanges);
        Assert.IsNull(_manager.GetNextStage());
        Assert.IsFalse(_manager.TrySelectStage("STAGE-02"));
        _storage.Fail = false;
        Assert.IsTrue(_manager.RetrySave());
        Assert.IsTrue(_manager.TryClearCurrentStage(stage));
        Assert.AreEqual(2, _storage.Writes);
        Assert.AreSame(_catalog.Stages[1], _manager.GetNextStage());
        Assert.IsTrue(_manager.TrySelectStage("STAGE-02"));
    }

    /// <summary>순차 입장과 최종 스테이지의 다음 버튼 조건을 검사합니다.</summary>
    [Test]
    public void CompletesAllStages()
    {
        Assert.IsTrue(_manager.TryInitialize(_catalog, _storage));
        foreach (var stage in _catalog.Stages)
        {
            Assert.IsTrue(_manager.TrySelectStage(stage.StageId));
            Assert.IsTrue(_manager.TryConsumeSelectedStage(out var target));
            Assert.IsTrue(_manager.TryConfirmEntry(target));
            Assert.IsTrue(_manager.TryClearCurrentStage(stage));
        }
        Assert.IsNull(_manager.GetNextStage());
        Assert.AreEqual(_catalog.Stages.Count, _storage.Writes);
    }

    /// <summary>로드 취소 시 대기 잠금을 해제하고 직전 입장 복구와 해제를 구분하는지 확인합니다.</summary>
    [Test]
    public void CancelLoadingReleasesLockAndRestoresPreviousEntry()
    {
        Assert.IsTrue(_manager.TryInitialize(_catalog, _storage));
        Assert.IsTrue(_manager.TrySelectStage("STAGE-01"));
        Assert.IsTrue(_manager.TryConsumeSelectedStage(out var first));
        Assert.IsTrue(_manager.TryConfirmEntry(first));
        Assert.IsTrue(_manager.TryClearCurrentStage(first));

        Assert.IsTrue(_manager.TrySelectStage("STAGE-02"));
        Assert.IsTrue(_manager.TryConsumeSelectedStage(out _));
        Assert.IsFalse(_manager.TrySelectStage("STAGE-02"));
        _manager.CancelLoading(restorePrevious: true);
        Assert.AreSame(first, _manager.CurrentStage);
        Assert.IsNull(_manager.SelectedStageId);
        Assert.IsTrue(_manager.TrySelectStage("STAGE-02"));

        Assert.IsTrue(_manager.TryConsumeSelectedStage(out _));
        _manager.CancelLoading(restorePrevious: false);
        Assert.IsNull(_manager.CurrentStage);
        Assert.IsTrue(_manager.TrySelectStage("STAGE-02"));
    }

    #endregion
}
