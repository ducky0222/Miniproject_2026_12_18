using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>실제 PlayScene의 직접 실행과 선택 입장을 사용자 기록 없이 검증합니다.</summary>
public sealed class StageEntryTests
{
    #region Constants and Fields

    // 빌드 목록에 등록하기 전에도 정식 씬을 명시적으로 실행합니다.
    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";

    /// <summary>두 번째 스테이지까지 열린 가상 기록입니다.</summary>
    private sealed class TestStorage : ISaveRepository
    {
        /// <summary>Inspector 기본값과 다른 맵을 선택할 수 있게 합니다.</summary>
        /// <param name="catalog">실제 빌드 목록입니다.</param>
        /// <returns>첫 스테이지를 완료한 기록입니다.</returns>
        public StageProgressService Load(StageCatalog catalog)
        {
            var progress = new StageProgressService(catalog);
            progress.TryClear("STAGE-01");
            return progress;
        }

        /// <summary>단순 입장 중 저장 시도를 감지합니다.</summary>
        /// <param name="progress">저장 요청을 받은 기록입니다.</param>
        public void Save(StageProgressService progress) => Assert.Fail("입장 중 저장이 요청되었습니다.");
    }

    #endregion

    #region Public Methods

    /// <summary>직접 실행 후 매니저를 준비하고 씬 전환, 입장 확정과 재시작을 검사합니다.</summary>
    /// <returns>에디터 플레이 전환과 씬 로드 완료 대기입니다.</returns>
    [UnityTest]
    public IEnumerator DirectAndSelectedEntry()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        AssertLoaded(catalog.Find("STAGE-01"));

        var root = new GameObject("입장 검증");
        root.SetActive(false);
        var progress = root.AddComponent<StageProgressManager>();
        Assert.IsTrue(progress.TryInitialize(catalog, new TestStorage()));
        root.SetActive(true);
        Assert.IsTrue(progress.TrySelectStage("STAGE-02"));
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
        Assert.AreSame(progress, StageProgressManager.Instance);
        Assert.IsNull(progress.SelectedStageId);
        Assert.AreEqual("STAGE-02", progress.CurrentStageId);
        AssertLoaded(progress.CurrentStage);
        Object.FindFirstObjectByType<PlayableCubemap>().RestartStage();
        AssertLoaded(progress.CurrentStage);
        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    /// <summary>활성 맵의 재시작 원본과 게임 준비 상태를 함께 검사합니다.</summary>
    /// <param name="expected">실제로 표시되어야 할 원본입니다.</param>
    private static void AssertLoaded(StageData expected)
    {
        var map = Object.FindFirstObjectByType<PlayableCubemap>();
        var serialized = new SerializedObject(map);
        Assert.AreSame(expected, serialized.FindProperty("_stage").objectReferenceValue);
        Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
    }

    #endregion
}
