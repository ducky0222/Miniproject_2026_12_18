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

/// <summary>TitleScene의 진행 관리자 배치, 시작 버튼 이동, 설정 팝업 유지와 뒤로가기 왕복을 검증합니다.</summary>
public sealed class TitleSceneIntegrationTests
{
    #region Constants and Fields

    // 정식 MainStream 타이틀 씬 경로입니다.
    private const string TitleScenePath = "Assets/Scenes/MainStream/TitleScene.unity";
    // 프로젝트 공통 한글 TMP 폰트 에셋 경로입니다.
    private const string FontPath = "Assets/Fonts/NotoSansKR-SemiBold SDF.asset";

    #endregion

    #region Public Methods

    /// <summary>TitleScene 에셋에 독립 루트 StageProgressManager와 카탈로그가 연결되었는지 확인합니다.</summary>
    [Test]
    public void TitleSceneHasRootProgressManagerAndControllerWiring()
    {
        var prevScene = EditorSceneManager.GetActiveScene().path;
        var scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        try
        {
            var manager = Object.FindFirstObjectByType<StageProgressManager>();
            Assert.IsNotNull(manager, "TitleScene에 StageProgressManager가 없습니다.");
            Assert.IsNull(manager.transform.parent, "StageProgressManager는 독립 루트 오브젝트여야 합니다.");
            Assert.IsNotNull(manager.Catalog, "StageProgressManager에 StageCatalog가 연결되지 않았습니다.");

            var controller = Object.FindFirstObjectByType<TitleSceneController>();
            Assert.IsNotNull(controller, "TitleScene에 TitleSceneController가 없습니다.");
            var so = new SerializedObject(controller);
            Assert.IsNotNull(so.FindProperty("_stageCatalog").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("_startButton").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("_exitButton").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("_errorPanel").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("_errorMessageText").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("_retryButton").objectReferenceValue);

            var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Assert.IsNotNull(expectedFont);
            var errorTexts = ((GameObject)so.FindProperty("_errorPanel").objectReferenceValue)
                .GetComponentsInChildren<TMP_Text>(true);
            Assert.Greater(errorTexts.Length, 0);
            foreach (var txt in errorTexts)
                Assert.AreSame(expectedFont, txt.font, $"오류 패널 TMP 폰트 불일치: {txt.gameObject.name}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }

    /// <summary>TitleScene에서 시작 버튼으로 SelectScene 진입 후 뒤로가기로 TitleScene 복귀까지 매니저가 유지되는지 검증합니다.</summary>
    /// <returns>플레이 모드 진입과 실제 씬 전환을 기다립니다.</returns>
    [UnityTest]
    public IEnumerator TitleStartToSelectAndBackPreservesManagerAndOptionPopup()
    {
        yield return new EnterPlayMode();
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        var directory = Path.Combine(Path.GetTempPath(), "TitleFlow-" + System.Guid.NewGuid());
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            // 에디터에서 TitleScene이 이미 열려 있어 EnterPlayMode 시 자동 생성된 기존 인스턴스를 정리합니다.
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);

            // 사용자 실제 progress.json에 영향을 주지 않도록 임시 저장소 매니저를 먼저 등록합니다.
            var root = new GameObject("타이틀 통합 검증");
            root.SetActive(false);
            var manager = root.AddComponent<StageProgressManager>();
            Assert.IsTrue(manager.TryInitialize(catalog, new JsonSaveRepository(directory)));
            root.SetActive(true);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(TitleScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            Assert.AreSame(manager, StageProgressManager.Instance);
            var titleController = Object.FindFirstObjectByType<TitleSceneController>();
            Assert.IsNotNull(titleController);

            // 기존 OptionButton(CreatePopup) -> GameConfigPopupArea 연결이 유지되는지 확인합니다.
            var optionGo = GameObject.Find("OptionButton(CreatePopup)");
            Assert.IsNotNull(optionGo);
            var optionBtn = optionGo.GetComponent<Button>();
            var popup = FindInactiveByName("GameConfigPopupArea");
            Assert.IsNotNull(popup);
            Assert.IsFalse(popup.activeSelf);
            optionBtn.onClick.Invoke();
            Assert.IsTrue(popup.activeSelf, "기존 환경설정 팝업 열기 연결이 손상되었습니다.");
            popup.SetActive(false);

            // 시작 버튼 클릭 시 실제 Build Settings의 SelectScene으로 이동해야 합니다.
            var startGo = GameObject.Find("StartButton(ToStageSelectScene)");
            Assert.IsNotNull(startGo);
            startGo.GetComponent<Button>().onClick.Invoke();

            float deadline = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().name != "SelectScene")
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"SelectScene 전환 시간 초과 (현재 씬: {SceneManager.GetActiveScene().name})");
                yield return null;
            }
            yield return null;

            Assert.AreSame(manager, StageProgressManager.Instance);
            var selectController = Object.FindFirstObjectByType<StageSelectUIController>();
            Assert.IsNotNull(selectController);
            Assert.AreEqual("STAGE-01", selectController.CurrentStage.StageId);

            // SelectScene에서 뒤로가기 클릭 시 TitleScene으로 정상 복귀해야 합니다.
            Assert.IsTrue(selectController.ReturnToTitle());
            deadline = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().name != "TitleScene")
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"TitleScene 복귀 시간 초과 (현재 씬: {SceneManager.GetActiveScene().name})");
                yield return null;
            }
            yield return null;

            Assert.AreSame(manager, StageProgressManager.Instance);
            Assert.IsNotNull(Object.FindFirstObjectByType<TitleSceneController>());
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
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

    #region Private Methods

    /// <summary>비활성 상태 포함해 현재 씬에서 이름이 일치하는 오브젝트를 찾습니다.</summary>
    /// <param name="targetName">찾을 오브젝트 이름입니다.</param>
    /// <returns>일치하는 첫 GameObject이며 없으면 null입니다.</returns>
    private static GameObject FindInactiveByName(string targetName)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == targetName) return all[i].gameObject;
        }
        return null;
    }

    #endregion
}
