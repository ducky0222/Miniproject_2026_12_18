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

/// <summary>PlayScene의 일시정지 팝업(배치/NPC 이동)과 클리어 결과창 동작 및 레이아웃 계층을 검증합니다.</summary>
public sealed class PlayScenePopupTests
{
    #region Constants and Fields

    // 정식 MainStream 플레이 씬 경로입니다.
    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";
    // 프로젝트 공통 한글 TMP 폰트 에셋 경로입니다.
    private const string FontPath = "Assets/Fonts/NotoSansKR-SemiBold SDF.asset";

    #endregion

    #region Public Methods

    /// <summary>일시정지 팝업과 클리어 결과창의 Canvas 직계 배치, 폰트 일치, 배치/NPC 일시정지와 클리어 전환을 검증합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator PauseAndClearPopupsWorkAcrossPlacementNpcAndFinalStage()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset"));
        var expectedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        Assert.IsNotNull(catalog);
        Assert.IsNotNull(expectedFont);

        var stage1 = CloneSolvableStageAt(catalog, 0);
        var stage2 = CloneSolvableStageAt(catalog, 1);
        int lastIndex = catalog.Stages.Count - 1;
        var lastStage = CloneSolvableStageAt(catalog, lastIndex);

        var directory = Path.Combine(Path.GetTempPath(), "PlayPopups-" + System.Guid.NewGuid());
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            CleanupManagerOnly();
            var manager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(manager.TrySelectStage(stage1.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            yield return null;

            var canvas = Object.FindFirstObjectByType<Canvas>();
            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            var pauseUi = Object.FindFirstObjectByType<PlayPausePopupUI>();
            var clearUi = Object.FindFirstObjectByType<StageClearResultUI>();
            Assert.IsNotNull(canvas);
            Assert.IsNotNull(map);
            Assert.IsNotNull(pauseUi);
            Assert.IsNotNull(clearUi);

            // 1. 구조 검증: 두 팝업 모두 Canvas 직계 자식 + 루트 Image 배경 + 하단 재시작/초기화 제거 + TMP 폰트 일치.
            var pauseRoot = canvas.transform.Find("PausePopup");
            var clearRoot = canvas.transform.Find("ClearResultPopup");
            var actionDialog = canvas.transform.Find("ActionDialog");
            Assert.IsNotNull(pauseRoot, "PausePopup은 Canvas 직계 자식이어야 합니다.");
            Assert.IsNotNull(clearRoot, "ClearResultPopup은 Canvas 직계 자식이어야 합니다.");
            Assert.IsNotNull(actionDialog, "ActionDialog는 PausePopup 위에 뜨도록 Canvas 직계 자식이어야 합니다.");
            Assert.IsNotNull(pauseRoot.GetComponent<Image>());
            Assert.IsNotNull(clearRoot.GetComponent<Image>());
            Assert.Greater(actionDialog.GetSiblingIndex(), pauseRoot.GetSiblingIndex());
            Assert.IsFalse(pauseRoot.gameObject.activeSelf);
            Assert.IsFalse(clearRoot.gameObject.activeSelf);

            var bottomLeft = GameObject.Find("BottomLeftArea");
            Assert.IsNotNull(bottomLeft);
            Assert.IsNull(bottomLeft.transform.Find("RestartButton"));
            Assert.IsNull(bottomLeft.transform.Find("ResetButton"));
            Assert.IsNotNull(bottomLeft.transform.Find("UndoButton"));

            AssertAllTmpUseFont(pauseRoot, expectedFont);
            AssertAllTmpUseFont(clearRoot, expectedFont);

            // 2. 맵 배치 중 일시정지 검증: 제목, 재시작 비활성, 계속하기 복귀.
            map.RestartStage();
            map.RequestPause();
            Assert.AreEqual(GameState.PlacementPaused, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(pauseUi.IsOpen);

            var pauseSo = new SerializedObject(pauseUi);
            var pauseTitle = (TMP_Text)pauseSo.FindProperty("_titleText").objectReferenceValue;
            var pauseRestartBtn = (Button)pauseSo.FindProperty("_restartButton").objectReferenceValue;
            var pauseResumeBtn = (Button)pauseSo.FindProperty("_resumeButton").objectReferenceValue;
            var pauseHint = (TMP_Text)pauseSo.FindProperty("_primaryHintText").objectReferenceValue;
            Assert.AreEqual("맵 배치 중 일시정지", pauseTitle.text);
            Assert.IsFalse(pauseRestartBtn.interactable);
            Assert.AreEqual("재시작 버튼 비활성화", pauseHint.text);

            pauseResumeBtn.onClick.Invoke();
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
            Assert.IsFalse(pauseUi.IsOpen);

            // 3. NPC 이동 중 일시정지 검증: 제목, 재시작 활성, 재시작 클릭 시 Placement 복구 및 팝업 닫힘.
            Assert.IsTrue(map.StartNpc());
            Assert.AreEqual(GameState.NpcRunning, GameStateManager.Instance.CurrentState);
            map.RequestPause();
            Assert.AreEqual(GameState.Observing, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(pauseUi.IsOpen);
            Assert.AreEqual("NPC 이동 중 일시정지", pauseTitle.text);
            Assert.IsTrue(pauseRestartBtn.interactable);
            Assert.AreEqual("재시작 시 NPC 실행 직전 배치로 복구", pauseHint.text);

            pauseRestartBtn.onClick.Invoke();
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
            Assert.IsFalse(pauseUi.IsOpen);

            // 4. STAGE-01 클리어 -> ClearResultPopup 표시 -> 다음 스테이지 클릭으로 STAGE-02 로드.
            Assert.IsTrue(map.StartNpc());
            TickNpcOnce(map, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(clearUi.IsOpen);

            var clearSo = new SerializedObject(clearUi);
            var clearHeading = (TMP_Text)clearSo.FindProperty("_headingText").objectReferenceValue;
            var clearInfo = (TMP_Text)clearSo.FindProperty("_stageInfoText").objectReferenceValue;
            var nextBtn = (Button)clearSo.FindProperty("_nextStageButton").objectReferenceValue;
            var retrySaveBtn = (Button)clearSo.FindProperty("_retrySaveButton").objectReferenceValue;
            var clearRestartBtn = (Button)clearSo.FindProperty("_restartButton").objectReferenceValue;
            var clearSelectBtn = (Button)clearSo.FindProperty("_stageSelectButton").objectReferenceValue;

            Assert.AreEqual("STAGE CLEAR", clearHeading.text);
            Assert.AreEqual("STAGE-01 클리어", clearInfo.text);
            Assert.IsTrue(nextBtn.gameObject.activeSelf);
            Assert.IsFalse(retrySaveBtn.gameObject.activeSelf);
            Assert.IsTrue(clearRestartBtn.gameObject.activeSelf);
            Assert.IsTrue(clearSelectBtn.gameObject.activeSelf);

            nextBtn.onClick.Invoke();
            Assert.IsFalse(clearUi.IsOpen);
            Assert.AreSame(stage2, map.CurrentStage);
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);

            // 5. 마지막 스테이지(STAGE-10) 클리어 시 다음 스테이지 버튼이 숨겨지고 스테이지 선택이 정상 동작하는지 검증.
            var fullProgress = new StageProgressService(catalog);
            for (int i = 0; i < lastIndex; i++) fullProgress.TryClear(catalog.Stages[i].StageId);
            new JsonSaveRepository(directory).Save(fullProgress);

            CleanupManagerOnly();
            var lastManager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(lastManager.TrySelectStage(lastStage.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            yield return null;

            var lastMap = Object.FindFirstObjectByType<PlayableCubemap>();
            var lastClearUi = Object.FindFirstObjectByType<StageClearResultUI>();
            lastMap.RestartStage();
            Assert.IsTrue(lastMap.StartNpc());
            TickNpcOnce(lastMap, 1f);

            Assert.IsTrue(lastClearUi.IsOpen);
            var lastClearSo = new SerializedObject(lastClearUi);
            var lastInfo = (TMP_Text)lastClearSo.FindProperty("_stageInfoText").objectReferenceValue;
            var lastNextBtn = (Button)lastClearSo.FindProperty("_nextStageButton").objectReferenceValue;
            var lastSelectBtn = (Button)lastClearSo.FindProperty("_stageSelectButton").objectReferenceValue;
            Assert.AreEqual("STAGE-10 클리어", lastInfo.text);
            Assert.IsFalse(lastNextBtn.gameObject.activeSelf, "STAGE-10 클리어 시 다음 스테이지 버튼은 숨겨져야 합니다.");

            string loadedScene = null;
            lastClearUi.SceneLoader = name => { loadedScene = name; return true; };
            lastSelectBtn.onClick.Invoke();
            Assert.AreEqual("SelectScene", loadedScene);
            Assert.IsNull(lastManager.CurrentStage);

            // 6. 에디터 단독 PlayScene 실행(StageProgressManager 없음)에서도 저장 없이 클리어 팝업이 표시되는지 검증.
            CleanupManagerOnly();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<PlaySceneController>());
            var directMap = Object.FindFirstObjectByType<PlayableCubemap>();
            var directClearUi = Object.FindFirstObjectByType<StageClearResultUI>();
            Assert.IsTrue(directMap.LoadStage(stage1));
            Assert.IsTrue(directMap.StartNpc());
            TickNpcOnce(directMap, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(directClearUi.IsOpen, "에디터 단독 실행에서도 클리어 결과 팝업이 표시되어야 합니다.");
            var directSo = new SerializedObject(directClearUi);
            var directNextBtn = (Button)directSo.FindProperty("_nextStageButton").objectReferenceValue;
            var directRestartBtn = (Button)directSo.FindProperty("_restartButton").objectReferenceValue;
            Assert.IsFalse(directNextBtn.gameObject.activeSelf, "단독 테스트 실행에서는 다음 스테이지 버튼이 숨겨져야 합니다.");
            directRestartBtn.onClick.Invoke();
            Assert.IsFalse(directClearUi.IsOpen);
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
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

    /// <summary>지정한 루트 하위의 모든 TMP 텍스트가 프로젝트 표준 폰트를 사용하는지 확인합니다.</summary>
    private static void AssertAllTmpUseFont(Transform root, TMP_FontAsset expectedFont)
    {
        var texts = root.GetComponentsInChildren<TMP_Text>(true);
        Assert.Greater(texts.Length, 0);
        foreach (var t in texts)
            Assert.AreSame(expectedFont, t.font, $"TMP 폰트 불일치: {t.gameObject.name}");
    }

    /// <summary>지정 순번 스테이지를 한 칸 직진 클리어 배치로 복제 교체합니다.</summary>
    private static StageData CloneSolvableStageAt(StageCatalog catalog, int index)
    {
        var stage = Object.Instantiate(catalog.Stages[index]);
        stage.name = catalog.Stages[index].name;
        var so = new SerializedObject(stage);
        var cells = so.FindProperty("_cells");
        for (int i = 0; i < cells.arraySize; i++)
        {
            var type = i switch
            {
                6 => MapObjectType.Player,
                12 => MapObjectType.Npc,
                13 => MapObjectType.Goal,
                _ => MapObjectType.None
            };
            var cell = cells.GetArrayElementAtIndex(i);
            cell.FindPropertyRelative("_occupant").intValue = (int)type;
            cell.FindPropertyRelative("_subtype").intValue = 0;
        }
        so.FindProperty("_npcStartDirection").intValue = (int)CubeEdge.East;
        so.ApplyModifiedPropertiesWithoutUndo();
        var list = new SerializedObject(catalog);
        list.FindProperty("_stages").GetArrayElementAtIndex(index).objectReferenceValue = stage;
        list.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }

    /// <summary>고정 시간으로 NPC 이동과 도착 판정을 진행합니다.</summary>
    private static void TickNpcOnce(PlayableCubemap map, float seconds)
    {
        var tick = typeof(PlayableCubemap).GetMethod("TickNpc",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(tick);
        tick.Invoke(map, new object[] { seconds });
    }

    /// <summary>임시 저장소를 사용하는 StageProgressManager를 생성합니다.</summary>
    private static StageProgressManager CreateManager(StageCatalog catalog, ISaveRepository repository)
    {
        var root = new GameObject("팝업 검증 매니저");
        root.SetActive(false);
        var manager = root.AddComponent<StageProgressManager>();
        Assert.IsTrue(manager.TryInitialize(catalog, repository));
        root.SetActive(true);
        return manager;
    }

    /// <summary>DontDestroyOnLoad에 남아 있는 진행 관리자를 정리합니다.</summary>
    private static void CleanupManagerOnly()
    {
        if (StageProgressManager.Instance)
            Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
    }

    #endregion
}
