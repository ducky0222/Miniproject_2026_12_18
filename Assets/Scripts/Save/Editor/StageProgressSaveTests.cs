using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;

/// <summary>매 테스트에서 실제 사용자 폴더와 분리된 임시 파일로 진행 기록을 검증합니다.</summary>
public sealed class StageProgressSaveTests
{
    #region Constants and Fields

    // 테스트마다 새로 만든 폴더만 정리합니다.
    private string _directory;
    // 손상 상황을 재현할 원본 파일입니다.
    private string _main;
    // 빌드용 목록을 읽기 전용으로 참조합니다.
    private StageCatalog _catalog;
    // 임시 폴더에만 쓰는 저장소입니다.
    private ISaveRepository _repository;

    #endregion

    #region Public Methods

    /// <summary>다른 테스트와 겹치지 않는 파일 경로를 준비합니다.</summary>
    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "StageProgress-" + Guid.NewGuid());
        _main = Path.Combine(_directory, "progress.json");
        _catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        _repository = new JsonSaveRepository(_directory);
    }

    /// <summary>테스트가 만든 파일만 지웁니다.</summary>
    [TearDown]
    public void TearDown()
    {
        if (!Directory.Exists(_directory)) return;
        foreach (string name in new[] { "progress.json", "progress.backup.json", "progress.tmp" })
            File.Delete(Path.Combine(_directory, name));
        Directory.Delete(_directory);
    }

    /// <summary>최초 실행부터 마지막 클리어까지 새 저장소에서 매번 복원합니다.</summary>
    [Test]
    public void RoundTrip()
    {
        var progress = _repository.Load(_catalog);
        Assert.IsTrue(File.Exists(_main));
        Assert.IsFalse(progress.CanEnter("STAGE-02"));
        foreach (var stage in _catalog.Stages)
        {
            Assert.IsTrue(progress.TryClear(stage.StageId));
            _repository.Save(progress);
            progress = new JsonSaveRepository(_directory).Load(_catalog);
            Assert.AreEqual(StageProgressState.Cleared, progress.GetState(stage.StageId));
            Assert.IsFalse(progress.TryClear(stage.StageId));
        }
        foreach (var stage in _catalog.Stages)
            Assert.AreEqual(StageProgressState.Cleared, progress.GetState(stage.StageId));
    }

    /// <summary>원본이 깨졌을 때 이전 정상본으로 복구하고 사본도 보존합니다.</summary>
    [Test]
    public void RecoversBackup()
    {
        var progress = _repository.Load(_catalog);
        progress.TryClear("STAGE-01");
        _repository.Save(progress);
        progress.TryClear("STAGE-02");
        _repository.Save(progress);
        File.WriteAllText(_main, "{");
        Assert.IsTrue(_repository.Load(_catalog).CanEnter("STAGE-02"));
        Assert.IsFalse(_repository.Load(_catalog).CanEnter("STAGE-03"));
        Assert.AreEqual(File.ReadAllText(Path.Combine(_directory, "progress.backup.json")), File.ReadAllText(_main));
    }

    /// <summary>최초 저장 도중 교체 직전에 중단되면 완성된 임시 기록을 살립니다.</summary>
    [Test]
    public void RecoversTemporaryFile()
    {
        _repository.Load(_catalog);
        File.Move(_main, Path.Combine(_directory, "progress.tmp"));
        Assert.IsTrue(_repository.Load(_catalog).CanEnter("STAGE-01"));
        Assert.IsTrue(File.Exists(_main));
    }

    /// <summary>정상 사본이 없는 잘못된 기록을 초기값으로 덮어쓰지 않습니다.</summary>
    /// <param name="json">잘못된 저장 데이터입니다.</param>
    [TestCase("{}")]
    [TestCase("{\"version\":1,\"unlockedStageIds\":[\"STAGE-01\"],\"clearedStageIds\":[\"STAGE-01\"]}")]
    [TestCase("{\"version\":1,\"unlockedStageIds\":[\"STAGE-01\",\"STAGE-03\"],\"clearedStageIds\":[\"STAGE-01\"]}")]
    [TestCase("{\"version\":1,\"unlockedStageIds\":[\"STAGE-01\",\"STAGE-01\"],\"clearedStageIds\":[]}")]
    [TestCase("{\"version\":1,\"unlockedStageIds\":[\"STAGE-01\",\"UNKNOWN\"],\"clearedStageIds\":[]}")]
    [TestCase("{\"version\":1,\"unlockedStageIds\":[\"STAGE-01\"],\"clearedStageIds\":[\"STAGE-02\"]}")]
    public void PreservesInvalidFile(string json)
    {
        _repository.Load(_catalog);
        File.WriteAllText(_main, json);
        Assert.Throws<InvalidDataException>(() => _repository.Load(_catalog));
        Assert.AreEqual(json, File.ReadAllText(_main));
    }

    /// <summary>구버전 실행 시 최신 저장 파일을 보호합니다.</summary>
    [Test]
    public void PreservesNewerVersion()
    {
        var progress = _repository.Load(_catalog);
        _repository.Save(progress);
        const string json = "{\"version\":2}";
        File.WriteAllText(_main, json);
        Assert.Throws<NotSupportedException>(() => _repository.Load(_catalog));
        Assert.AreEqual(json, File.ReadAllText(_main));
    }

    #endregion
}
