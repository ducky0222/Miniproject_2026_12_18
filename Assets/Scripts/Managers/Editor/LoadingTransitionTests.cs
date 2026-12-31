using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Utilities;

/// <summary>LoadingScene 경유 비동기 전환, 랜덤 배경, Slider 진행률과 원형 비네트 입장 연출을 검증합니다.</summary>
public sealed class LoadingTransitionTests
{
    #region Constants and Fields

    private const string LoadingScenePath = "Assets/Scenes/MainStream/LoadingScene.unity";
    private const string FontPath = "Assets/Fonts/NotoSansKR-SemiBold SDF.asset";

    #endregion

    #region EditMode Tests

    /// <summary>LoadingScene 에셋의 UI 배치, TMP 폰트, 3종 랜덤 배경과 Build Settings 등록을 확인합니다.</summary>
    [Test]
    public void LoadingScene_HasValidWiringFontBackgroundsAndBuildSetting()
    {
        bool inBuild = false;
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.enabled && s.path == LoadingScenePath)
            {
                inBuild = true;
                break;
            }
        }
        Assert.IsTrue(inBuild, "LoadingScene.unity가 Build Settings에 활성화 등록되어야 합니다.");

        string prevScene = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single);
        try
        {
            var controller = Object.FindFirstObjectByType<LoadingSceneController>();
            Assert.IsNotNull(controller, "LoadingScene에 LoadingSceneController가 있어야 합니다.");

            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_backgroundImage").objectReferenceValue, "_backgroundImage가 연결되어야 합니다.");
            Assert.IsNotNull(so.FindProperty("_loadingSlider").objectReferenceValue, "_loadingSlider가 연결되어야 합니다.");
            Assert.IsNotNull(so.FindProperty("_loadingText").objectReferenceValue, "_loadingText가 연결되어야 합니다.");

            var bgSprites = so.FindProperty("_backgroundSprites");
            Assert.AreEqual(3, bgSprites.arraySize, "랜덤 배경 스프라이트 3종(Day/Sunset/Night)이 연결되어야 합니다.");
            for (int i = 0; i < 3; i++)
                Assert.IsNotNull(bgSprites.GetArrayElementAtIndex(i).objectReferenceValue, $"배경 스프라이트[{i}]가 null입니다.");

            Assert.IsNotNull(so.FindProperty("_handleImage").objectReferenceValue, "_handleImage가 연결되어야 합니다.");
            var defaultHandle = (Sprite)so.FindProperty("_defaultHandleSprite").objectReferenceValue;
            Assert.IsNotNull(defaultHandle, "_defaultHandleSprite가 연결되어야 합니다.");
            Assert.AreEqual("Side_00", defaultHandle.name);

            var hopSprites = so.FindProperty("_hopSprites");
            Assert.AreEqual(60, hopSprites.arraySize, "Hop_R 스프라이트 60프레임이 연결되어야 합니다.");

            var slider = (Slider)so.FindProperty("_loadingSlider").objectReferenceValue;
            Assert.AreEqual(Selectable.Transition.None, slider.transition, "비활성 Slider 색 변화 방지를 위해 Transition.None이어야 합니다.");
            Assert.LessOrEqual(slider.GetComponent<RectTransform>().sizeDelta.y, 100f);
            Assert.Greater(slider.GetComponent<RectTransform>().sizeDelta.y, 32f);

            var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var loadingTmp = (TMP_Text)so.FindProperty("_loadingText").objectReferenceValue;
            Assert.AreEqual("LOADING", loadingTmp.text);
            Assert.AreSame(expectedFont, loadingTmp.font, "LOADING 텍스트에 NotoSansKR-SemiBold SDF 폰트가 적용되어야 합니다.");
        }
        finally
        {
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }

    #endregion

    #region PlayMode Tests

    /// <summary>TitleScene에서 SelectScene과 PlayScene을 오갈 때 LoadingScene과 비네트 연출이 정상 완주되는지 검증합니다.</summary>
    [UnityTest]
    public IEnumerator MainStreamTransitions_RouteThroughLoadingScene_WithRandomBgSliderAndVignette()
    {
        yield return new EnterPlayMode();

        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        var directory = Path.Combine(Path.GetTempPath(), "LoadingFlow-" + System.Guid.NewGuid());
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;

        try
        {
            // 에디터에서 LoadingScene 등이 열려 있었다면 먼저 TitleScene으로 정리해 잔여 코루틴을 중단합니다.
            SceneManager.LoadScene("TitleScene");
            yield return null;

            // 사용자 실제 progress.json을 건드리지 않도록 임시 저장소 기반 StageProgressManager를 등록합니다.
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
            if (SceneTransitionManager.Instance)
                Object.DestroyImmediate(SceneTransitionManager.Instance.gameObject);

            var progressRoot = new GameObject("StageProgressManager");
            progressRoot.SetActive(false);
            var progress = progressRoot.AddComponent<StageProgressManager>();
            Assert.IsTrue(progress.TryInitialize(catalog, new JsonSaveRepository(directory)));
            progressRoot.SetActive(true);

            // 1. TitleScene 로드 및 시작 요청
            var loadTitle = SceneManager.LoadSceneAsync("TitleScene");
            while (loadTitle != null && !loadTitle.isDone) yield return null;
            yield return null;

            var titleController = Object.FindFirstObjectByType<TitleSceneController>();
            Assert.IsNotNull(titleController, "TitleSceneController가 씬에 있어야 합니다.");
            Assert.IsTrue(titleController.StartGame(), "TitleScene에서 게임 시작 요청이 성공해야 합니다.");

            // 2. LoadingScene 경유, 랜덤 배경 3종 중 적용, 기본 Slider 및 LOADING TMP 폰트 검증
            yield return WaitForScene("LoadingScene", 3f);
            yield return null;

            var loadingController = Object.FindFirstObjectByType<LoadingSceneController>();
            Assert.IsNotNull(loadingController, "LoadingSceneController가 있어야 합니다.");
            Assert.IsNotNull(SceneTransitionManager.Instance, "SceneTransitionManager 싱글톤이 생성되어야 합니다.");
            Assert.IsTrue(SceneTransitionManager.Instance is SingletonDontDestroy<SceneTransitionManager>,
                "SceneTransitionManager는 SingletonDontDestroy를 상속해야 합니다.");

            var activeBg = loadingController.ActiveBackgroundSprite;
            Assert.IsNotNull(activeBg, "LoadingScene 배경 스프라이트가 설정되어야 합니다.");
            Assert.IsTrue(
                activeBg.name == "Day" || activeBg.name == "Sunset" || activeBg.name == "Night",
                $"배경은 Day/Sunset/Night 중 하나여야 합니다. 실제={activeBg.name}");

            var slider = Object.FindFirstObjectByType<Slider>();
            Assert.IsNotNull(slider, "LoadingScene에 기본 Slider가 있어야 합니다.");
            Assert.IsFalse(slider.interactable, "로딩 슬라이더는 사용자 입력을 받지 않아야 합니다.");

            // 중복 전환 차단 확인
            Assert.IsFalse(SceneTransitionManager.TryLoad("TitleScene"), "전환 진행 중 중복 전환은 차단되어야 합니다.");

            // 3. SelectScene 도착 및 비네트 페이드인 완료 검증
            yield return WaitForScene("SelectScene", 6f);
            yield return WaitForTransitionComplete(4f);

            Assert.IsFalse(SceneTransitionManager.Instance.IsTransitioning, "도착 후 전환 상태가 종료되어야 합니다.");
            Assert.IsFalse(SceneTransitionManager.Instance.IsOverlayActive, "비네트 완료 후 오버레이는 비활성화되어야 합니다.");

            // 4. SelectScene -> LoadingScene -> PlayScene 전환 및 선택 스테이지 유지 검증
            var selectController = Object.FindFirstObjectByType<StageSelectUIController>();
            Assert.IsNotNull(selectController, "StageSelectUIController가 있어야 합니다.");
            yield return null;

            string expectedStageId = selectController.CurrentStage ? selectController.CurrentStage.StageId : null;
            Assert.IsFalse(string.IsNullOrEmpty(expectedStageId), "선택된 해금 스테이지가 있어야 합니다.");
            Assert.IsTrue(selectController.StartSelectedStage(), "스테이지 시작 요청이 성공해야 합니다.");

            yield return WaitForScene("LoadingScene", 3f);
            yield return WaitForScene("PlayScene", 6f);
            yield return WaitForTransitionComplete(4f);

            Assert.IsNotNull(StageProgressManager.Instance, "StageProgressManager가 LoadingScene 경유 후에도 유지되어야 합니다.");
            Assert.IsNotNull(StageProgressManager.Instance.CurrentStage, "PlayScene에서 선택 스테이지가 정상 로드되어야 합니다.");
            Assert.AreEqual(expectedStageId, StageProgressManager.Instance.CurrentStage.StageId);

            // 5. PlayScene -> LoadingScene -> SelectScene 복귀 및 미등록 씬 거부 검증
            Assert.IsFalse(SceneTransitionManager.TryLoad("NonExistentScene_XYZ_999"));
            Assert.IsTrue(SceneTransitionManager.TryLoad("SelectScene"), "SelectScene 복귀 전환이 시작되어야 합니다.");
            yield return WaitForScene("LoadingScene", 3f);
            yield return WaitForScene("SelectScene", 6f);
            yield return WaitForTransitionComplete(4f);
            Assert.IsFalse(SceneTransitionManager.Instance.IsTransitioning);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
            if (SceneTransitionManager.Instance)
                Object.DestroyImmediate(SceneTransitionManager.Instance.gameObject);
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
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

    #region Helper Methods

    /// <summary>지정한 이름의 씬이 활성화될 때까지 제한 시간 내에서 대기합니다.</summary>
    private static IEnumerator WaitForScene(string sceneName, float timeoutSeconds)
    {
        float elapsed = 0f;
        while (SceneManager.GetActiveScene().name != sceneName)
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed > timeoutSeconds)
                Assert.Fail($"'{sceneName}' 씬 전환이 {timeoutSeconds:0.0}초 내에 완료되지 않았습니다. 현재='{SceneManager.GetActiveScene().name}'");
            yield return null;
        }
    }

    /// <summary>SceneTransitionManager의 비네트 입장 연출이 끝날 때까지 제한 시간 내에서 대기합니다.</summary>
    private static IEnumerator WaitForTransitionComplete(float timeoutSeconds)
    {
        float elapsed = 0f;
        while (SceneTransitionManager.Instance &&
            (SceneTransitionManager.Instance.IsTransitioning || SceneTransitionManager.Instance.IsOverlayActive))
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed > timeoutSeconds)
                Assert.Fail($"비네트 전환 완료가 {timeoutSeconds:0.0}초 내에 끝나지 않았습니다.");
            yield return null;
        }
    }

    #endregion
}
