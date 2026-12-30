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

/// <summary>PlayScene의 전체 텍스트 TMP 폰트 통일, InGameUIController/ObjectHoverTooltip 런타임 TMP 동작 및 TestScene_JW 호환성을 검증합니다.</summary>
public sealed class PlaySceneFontTests
{
    #region Constants and Fields

    // 정식 MainStream 플레이 씬 경로입니다.
    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";
    // 기존 Legacy Text 호환성을 유지해야 하는 테스트 씬 경로입니다.
    private const string TestScenePath = "Assets/Scenes/TestScene_JW.unity";
    // 프로젝트 표준 한글 TMP 폰트 에셋 경로입니다.
    private const string FontPath = "Assets/Fonts/NotoSansKR-SemiBold SDF.asset";

    #endregion

    #region Public Methods

    /// <summary>PlayScene.unity에 Legacy Text와 타 폰트 TMP가 없고 표준 NotoSansKR-SemiBold SDF로 통일되었는지 확인합니다.</summary>
    [Test]
    public void PlaySceneUsesNotoSansKrTmpForAllTextsAndTooltip()
    {
        string prevScene = EditorSceneManager.GetActiveScene().path;
        var scene = EditorSceneManager.OpenScene(PlayScenePath, OpenSceneMode.Single);
        try
        {
            var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Assert.IsNotNull(expectedFont, "표준 폰트 에셋을 찾지 못했습니다.");
            Assert.IsNotNull(expectedFont.material, "표준 폰트 공유 머티리얼이 없습니다.");

            var roots = scene.GetRootGameObjects();
            int legacyCount = 0;
            int tmpCount = 0;
            foreach (var root in roots)
            {
                legacyCount += root.GetComponentsInChildren<Text>(true).Length;
                foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    tmpCount++;
                    Assert.AreSame(expectedFont, tmp.font, $"TMP 폰트 불일치: {tmp.gameObject.name}");
                    Assert.AreSame(expectedFont.material, tmp.fontSharedMaterial, $"TMP 머티리얼 불일치: {tmp.gameObject.name}");
                }
            }

            Assert.AreEqual(0, legacyCount, "PlayScene에는 Legacy Text가 남아 있으면 안 됩니다.");
            Assert.Greater(tmpCount, 0, "PlayScene에서 TMP_Text를 찾지 못했습니다.");

            var uiController = Object.FindFirstObjectByType<InGameUIController>();
            Assert.IsNotNull(uiController);
            var uiSo = new SerializedObject(uiController);
            Assert.IsNotNull(uiSo.FindProperty("_titleTmp").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_statusTmp").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_headingTmp").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_messageTmp").objectReferenceValue);

            var tooltip = Object.FindFirstObjectByType<ObjectHoverTooltip>();
            Assert.IsNotNull(tooltip);
            var tooltipSo = new SerializedObject(tooltip);
            Assert.AreSame(expectedFont, tooltipSo.FindProperty("_fontAsset").objectReferenceValue);
        }
        finally
        {
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }

    /// <summary>기존 TestScene_JW가 Legacy Text 기반 InGameUIController와 ObjectHoverTooltip 호환을 유지하는지 확인합니다.</summary>
    [Test]
    public void TestSceneJwKeepsLegacyUiCompatibility()
    {
        if (!File.Exists(TestScenePath))
            Assert.Ignore("TestScene_JW.unity가 존재하지 않습니다.");

        string prevScene = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
        try
        {
            var uiController = Object.FindFirstObjectByType<InGameUIController>();
            Assert.IsNotNull(uiController);
            var uiSo = new SerializedObject(uiController);
            Assert.IsNotNull(uiSo.FindProperty("_title").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_status").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_heading").objectReferenceValue);
            Assert.IsNotNull(uiSo.FindProperty("_message").objectReferenceValue);

            var tooltip = Object.FindFirstObjectByType<ObjectHoverTooltip>();
            if (tooltip)
            {
                var tooltipSo = new SerializedObject(tooltip);
                Assert.IsNull(tooltipSo.FindProperty("_fontAsset").objectReferenceValue);
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }

    /// <summary>PlayScene 런타임에서 InGameUIController TMP 갱신, ActionDialog 힌트, ObjectHoverTooltip TMP 카드 표시를 검증합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator PlaySceneRuntimeUiAndHoverTooltipUseNotoSansKrTmp()
    {
        yield return new EnterPlayMode();
        var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        Assert.IsNotNull(expectedFont);

        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var uiController = Object.FindFirstObjectByType<InGameUIController>();
            var tooltip = Object.FindFirstObjectByType<ObjectHoverTooltip>();
            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            Assert.IsNotNull(uiController);
            Assert.IsNotNull(tooltip);
            Assert.IsNotNull(map);

            // 1. 상단 제목/상태 TMP가 런타임에 정상 갱신되는지 확인합니다.
            var uiSo = new SerializedObject(uiController);
            var titleTmp = (TMP_Text)uiSo.FindProperty("_titleTmp").objectReferenceValue;
            var statusTmp = (TMP_Text)uiSo.FindProperty("_statusTmp").objectReferenceValue;
            var headingTmp = (TMP_Text)uiSo.FindProperty("_headingTmp").objectReferenceValue;
            var messageTmp = (TMP_Text)uiSo.FindProperty("_messageTmp").objectReferenceValue;
            var hintButton = (Button)uiSo.FindProperty("_hint").objectReferenceValue;
            var confirmButton = (Button)uiSo.FindProperty("_confirm").objectReferenceValue;

            Assert.AreEqual(map.BoardTitle, titleTmp.text);
            Assert.AreEqual("맵 배치 단계", statusTmp.text);

            // 2. 힌트 팝업 열기/닫기가 TMP로 정상 동작하는지 확인합니다.
            hintButton.onClick.Invoke();
            Assert.IsTrue(uiController.IsDialogOpen);
            Assert.AreEqual("힌트", headingTmp.text);
            Assert.IsFalse(string.IsNullOrWhiteSpace(messageTmp.text));
            confirmButton.onClick.Invoke();
            Assert.IsFalse(uiController.IsDialogOpen);

            // 3. ObjectHoverTooltip이 NotoSansKR TMP 카드를 생성해 표시하는지 확인합니다.
            Assert.IsNotNull(tooltip.TitleTmpText, "PlayScene 호버 툴팁 제목이 TMP로 생성되지 않았습니다.");
            Assert.IsNotNull(tooltip.BodyTmpText, "PlayScene 호버 툴팁 본문이 TMP로 생성되지 않았습니다.");
            Assert.AreSame(expectedFont, tooltip.TitleTmpText.font);
            Assert.AreSame(expectedFont, tooltip.BodyTmpText.font);
            Assert.AreSame(expectedFont.material, tooltip.TitleTmpText.fontSharedMaterial);
            Assert.AreSame(expectedFont.material, tooltip.BodyTmpText.fontSharedMaterial);

            // 최초 입장 NPC 등장 연출 완료 후 배치 상태에서 호버 툴팁을 검증합니다.
            map.RestartStage();
            yield return null;
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            var facesField = typeof(PlayableCubemap).GetField("_faces",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var faces = (Transform[])facesField.GetValue(map);
            var faceRoot = faces[(int)map.CurrentFace];
            Assert.IsNotNull(faceRoot);

            bool foundHoverTarget = false;
            const int center = StageData.FaceSize / 2;
            for (int row = 0; row < StageData.FaceSize && !foundHoverTarget; row++)
            {
                for (int col = 0; col < StageData.FaceSize && !foundHoverTarget; col++)
                {
                    Vector3 world = faceRoot.TransformPoint(new Vector3(col - center, row - center, 0f));
                    Vector3 screen = cam.WorldToScreenPoint(world);
                    tooltip.EvaluatePointer(screen, 1.5f, ignoreUiCheck: true);
                    if (tooltip.IsTooltipVisible)
                    {
                        foundHoverTarget = true;
                        Assert.IsFalse(string.IsNullOrWhiteSpace(tooltip.CurrentTitle));
                        Assert.IsFalse(string.IsNullOrWhiteSpace(tooltip.CurrentBody));
                    }
                }
            }
            Assert.IsTrue(foundHoverTarget, "PlayScene 보드 위에서 호버 툴팁 대상을 찾지 못했습니다.");
            tooltip.HideImmediate();

            // 4. 런타임에 생성된 툴팁 카드 포함 Canvas 전체에 Legacy Text가 0건인지 확인합니다.
            var canvas = Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(0, canvas.GetComponentsInChildren<Text>(true).Length, "런타임 Canvas에 Legacy Text가 남아 있습니다.");
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
        }
        yield return new ExitPlayMode();
    }

    #endregion
}
