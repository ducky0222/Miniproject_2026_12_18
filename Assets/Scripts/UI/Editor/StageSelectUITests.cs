using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>실제 SelectScene의 TMP 표시, 클리어 배지, 좌우 경계 비활성화와 시작 예약을 검증합니다.</summary>
public sealed class StageSelectUITests
{
    #region Constants and Fields

    // 정식 MainStream 스테이지 선택 씬 경로입니다.
    private const string SelectScenePath = "Assets/Scenes/MainStream/SelectScene.unity";
    // 프로젝트 공통 한글 TMP 폰트 에셋 경로입니다.
    private const string FontPath = "Assets/Fonts/NotoSansKR-SemiBold SDF.asset";

    #endregion

    #region Public Methods

    /// <summary>신규 시작, 중간 진행, 전체 클리어 상태에서 SelectScene UI와 시작 요청이 정확히 동작하는지 확인합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator DisplaysUnlockedStagesAndHandlesNavigationAndStart()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        Assert.IsNotNull(catalog);
        Assert.IsNotNull(expectedFont);

        var directory = Path.Combine(Path.GetTempPath(), "SelectUI-" + System.Guid.NewGuid());
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            // 1. 신규 시작(STAGE-01만 해금): STAGE-01 표시, CLEAR 숨김, 좌우 버튼 모두 비활성화.
            var manager = CreateManager(catalog, new JsonSaveRepository(directory));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SelectScenePath, parameters);
            yield return null;

            var controller = Object.FindFirstObjectByType<StageSelectUIController>();
            Assert.IsNotNull(controller);
            AssertAllTmpTextsUseProjectFont(expectedFont);

            var refs = ReadRefs(controller);
            Assert.AreEqual(1, controller.VisibleStageCount);
            Assert.AreEqual("STAGE-01", refs.StageNumber.text);
            Assert.AreEqual(catalog.Stages[0].StageName, refs.StageName.text);
            Assert.AreEqual("1 / 1", refs.PageIndicator.text);
            Assert.IsFalse(refs.ClearBadge.activeSelf);
            Assert.IsFalse(refs.PrevButton.interactable);
            Assert.IsFalse(refs.NextButton.interactable);
            Assert.IsTrue(refs.StartButton.interactable);

            // 2. STAGE-01~02 클리어 기록 저장 후 재진입: 아직 안 깬 최신 STAGE-03에 자동 포커스.
            var progress = new StageProgressService(catalog);
            Assert.IsTrue(progress.TryClear("STAGE-01"));
            Assert.IsTrue(progress.TryClear("STAGE-02"));
            new JsonSaveRepository(directory).Save(progress);

            CleanupManagerOnly();
            manager = CreateManager(catalog, new JsonSaveRepository(directory));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SelectScenePath, parameters);
            yield return null;

            controller = Object.FindFirstObjectByType<StageSelectUIController>();
            refs = ReadRefs(controller);
            var notified = new List<string>();
            controller.SelectedStageChanged += stage => notified.Add(stage.StageId);

            Assert.AreEqual(3, controller.VisibleStageCount);
            Assert.AreEqual("STAGE-03", refs.StageNumber.text);
            Assert.AreEqual(catalog.Stages[2].StageName, refs.StageName.text);
            Assert.AreEqual("3 / 3", refs.PageIndicator.text);
            Assert.IsFalse(refs.ClearBadge.activeSelf);
            Assert.IsTrue(refs.PrevButton.interactable);
            Assert.IsFalse(refs.NextButton.interactable);

            // 이전 버튼 클릭 시 STAGE-02(클리어 배지 표시, 좌우 모두 활성)로 이동.
            refs.PrevButton.onClick.Invoke();
            Assert.AreEqual("STAGE-02", refs.StageNumber.text);
            Assert.AreEqual(catalog.Stages[1].StageName, refs.StageName.text);
            Assert.AreEqual("2 / 3", refs.PageIndicator.text);
            Assert.IsTrue(refs.ClearBadge.activeSelf);
            Assert.IsTrue(refs.PrevButton.interactable);
            Assert.IsTrue(refs.NextButton.interactable);

            // 한 번 더 이전 클릭 시 STAGE-01(첫 항목이므로 이전 버튼 비활성).
            refs.PrevButton.onClick.Invoke();
            Assert.AreEqual("STAGE-01", refs.StageNumber.text);
            Assert.AreEqual("1 / 3", refs.PageIndicator.text);
            Assert.IsTrue(refs.ClearBadge.activeSelf);
            Assert.IsFalse(refs.PrevButton.interactable);
            Assert.IsTrue(refs.NextButton.interactable);
            CollectionAssert.AreEqual(new[] { "STAGE-02", "STAGE-01" }, notified);

            // 시작 버튼 클릭 시 현재 스테이지 ID를 예약하고 PlayScene 전환을 요청합니다.
            string loadedScene = null;
            controller.SceneLoader = name => { loadedScene = name; return true; };
            refs.StartButton.onClick.Invoke();
            Assert.AreEqual("STAGE-01", manager.SelectedStageId);
            Assert.AreEqual("PlayScene", loadedScene);

            // 뒤로가기 버튼 클릭 시 예약을 비우고 TitleScene 전환을 요청합니다.
            refs.BackButton.onClick.Invoke();
            Assert.IsNull(manager.SelectedStageId);
            Assert.AreEqual("TitleScene", loadedScene);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
            CleanupManagerOnly();
            if (Directory.Exists(directory))
            {
                foreach (string name in new[] { "progress.json", "progress.backup.json", "progress.tmp" })
                    File.Delete(Path.Combine(directory, name));
                Directory.Delete(directory);
            }
        }
        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    /// <summary>컨트롤러의 직렬화된 UI 참조를 테스트 검증용으로 묶습니다.</summary>
    private readonly struct ControllerRefs
    {
        public readonly TMP_Text StageNumber;
        public readonly TMP_Text StageName;
        public readonly TMP_Text PageIndicator;
        public readonly GameObject ClearBadge;
        public readonly Button PrevButton;
        public readonly Button NextButton;
        public readonly Button StartButton;
        public readonly Button BackButton;

        public ControllerRefs(StageSelectUIController controller)
        {
            var so = new SerializedObject(controller);
            StageNumber = (TMP_Text)so.FindProperty("_stageNumberText").objectReferenceValue;
            StageName = (TMP_Text)so.FindProperty("_stageNameText").objectReferenceValue;
            PageIndicator = (TMP_Text)so.FindProperty("_pageIndicatorText").objectReferenceValue;
            ClearBadge = (GameObject)so.FindProperty("_clearBadge").objectReferenceValue;
            PrevButton = (Button)so.FindProperty("_prevButton").objectReferenceValue;
            NextButton = (Button)so.FindProperty("_nextButton").objectReferenceValue;
            StartButton = (Button)so.FindProperty("_startButton").objectReferenceValue;
            BackButton = (Button)so.FindProperty("_backButton").objectReferenceValue;
        }
    }

    /// <summary>컨트롤러의 모든 필수 UI 참조가 연결되었는지 확인하고 반환합니다.</summary>
    /// <param name="controller">검증할 스테이지 선택 컨트롤러입니다.</param>
    /// <returns>연결된 UI 요소 묶음입니다.</returns>
    private static ControllerRefs ReadRefs(StageSelectUIController controller)
    {
        var refs = new ControllerRefs(controller);
        Assert.IsNotNull(refs.StageNumber);
        Assert.IsNotNull(refs.StageName);
        Assert.IsNotNull(refs.PageIndicator);
        Assert.IsNotNull(refs.ClearBadge);
        Assert.IsNotNull(refs.PrevButton);
        Assert.IsNotNull(refs.NextButton);
        Assert.IsNotNull(refs.StartButton);
        Assert.IsNotNull(refs.BackButton);
        return refs;
    }

    /// <summary>씬의 모든 TMP 텍스트가 지정한 한글 폰트 에셋을 사용하는지 검사합니다.</summary>
    /// <param name="expectedFont">프로젝트 표준 TMP 폰트 에셋입니다.</param>
    private static void AssertAllTmpTextsUseProjectFont(TMP_FontAsset expectedFont)
    {
        var texts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.Greater(texts.Length, 0);
        foreach (var text in texts)
            Assert.AreSame(expectedFont, text.font, $"TMP 폰트 불일치: {text.gameObject.name}");
    }

    /// <summary>임시 저장소를 사용하는 StageProgressManager를 생성합니다.</summary>
    /// <param name="catalog">스테이지 카탈로그입니다.</param>
    /// <param name="repository">테스트용 저장소입니다.</param>
    /// <returns>초기화된 진행 관리자입니다.</returns>
    private static StageProgressManager CreateManager(StageCatalog catalog, ISaveRepository repository)
    {
        var root = new GameObject("선택 화면 검증");
        root.SetActive(false);
        var manager = root.AddComponent<StageProgressManager>();
        Assert.IsTrue(manager.TryInitialize(catalog, repository));
        root.SetActive(true);
        return manager;
    }

    /// <summary>테스트 중 생성한 싱글톤 진행 관리자를 정리합니다.</summary>
    private static void CleanupManagerOnly()
    {
        if (StageProgressManager.Instance)
            Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
    }

    #endregion
}
