using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>실제 SelectScene에서 5x5 단면 맵 미리보기, 드래그 면 전환과 읽기 전용 보장을 검증합니다.</summary>
public sealed class StageMapPreviewUITests
{
    #region Constants and Fields

    // 정식 MainStream 스테이지 선택 씬 경로입니다.
    private const string SelectScenePath = "Assets/Scenes/MainStream/SelectScene.unity";

    /// <summary>미리보기 중 저장 요청이 발생하지 않는지 감시하는 메모리 저장소입니다.</summary>
    private sealed class ReadOnlyCheckStorage : ISaveRepository
    {
        public int SaveCount;

        public StageProgressService Load(StageCatalog catalog)
        {
            var progress = new StageProgressService(catalog);
            progress.TryClear("STAGE-01");
            return progress;
        }

        public void Save(StageProgressService progress) => SaveCount++;
    }

    #endregion

    #region Public Methods

    /// <summary>미리보기 렌더링, 드래그 면 전환, 스테이지 교체 초기화와 저장 무호출을 확인합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator RendersPreviewHandlesDragAndNeverMutatesProgress()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset");
        Assert.IsNotNull(catalog);

        var storage = new ReadOnlyCheckStorage();
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            var root = new GameObject("미리보기 검증");
            root.SetActive(false);
            var manager = root.AddComponent<StageProgressManager>();
            Assert.IsTrue(manager.TryInitialize(catalog, storage));
            root.SetActive(true);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SelectScenePath, parameters);
            yield return null;

            var selectCtrl = Object.FindFirstObjectByType<StageSelectUIController>();
            var preview = Object.FindFirstObjectByType<StageMapPreviewController>();
            Assert.IsNotNull(selectCtrl);
            Assert.IsNotNull(preview);

            // STAGE-01 클리어 상태이므로 최신 미클리어 해금 STAGE-02가 초기 미리보기에 표시되어야 합니다.
            Assert.AreSame(catalog.Stages[1], preview.CurrentStage);
            var startFace = preview.CurrentFace;
            Assert.AreEqual(CubeMapPreviewModel.FormatFaceLabel(startFace), preview.FaceDisplayLabel);

            // 25칸 격자가 생성되고 프리팹 기본 스프라이트가 축소 비율(ObjectScale)로 배치되었는지 확인합니다.
            var grid = preview.transform.Find("PreviewGrid");
            Assert.IsNotNull(grid);
            Assert.AreEqual(25, grid.childCount);
            int visibleIcons = 0;
            for (int i = 0; i < grid.childCount; i++)
            {
                var cell = grid.GetChild(i);
                var icon = cell.Find("ObjectSprite").GetComponent<Image>();
                if (icon.enabled && icon.sprite) visibleIcons++;
                var cellRt = cell.GetComponent<RectTransform>();
                var iconRt = icon.GetComponent<RectTransform>();
                Assert.AreEqual(cellRt.sizeDelta.x * preview.ObjectScale, iconRt.sizeDelta.x, 0.5f);
            }
            Assert.Greater(visibleIcons, 0, "현재 면에 표시된 오브젝트 스프라이트가 없습니다.");

            // 왼쪽으로 120px 드래그하면 오른쪽 인접 면으로 전환되고, 4회 반복 시 원면으로 복귀해야 합니다.
            var eventData = new PointerEventData(EventSystem.current) { position = new Vector2(500f, 500f) };
            preview.OnBeginDrag(eventData);
            eventData.position = new Vector2(380f, 500f);
            preview.OnDrag(eventData);
            preview.OnEndDrag(eventData);

            Assert.AreNotEqual(startFace, preview.CurrentFace);
            var labelText = new SerializedObject(preview).FindProperty("_faceLabelText").objectReferenceValue as TMP_Text;
            Assert.IsNotNull(labelText);
            Assert.AreEqual(preview.FaceDisplayLabel, labelText.text);

            for (int step = 0; step < 3; step++)
            {
                eventData.position = new Vector2(500f, 500f);
                preview.OnBeginDrag(eventData);
                eventData.position = new Vector2(380f, 500f);
                preview.OnDrag(eventData);
                preview.OnEndDrag(eventData);
            }
            Assert.AreEqual(startFace, preview.CurrentFace);
            Assert.AreEqual(0, preview.CurrentOrientation.QuarterTurns);

            // 이전 스테이지(STAGE-01)로 변경하면 미리보기도 STAGE-01 시작 면으로 즉시 초기화되어야 합니다.
            Assert.IsTrue(selectCtrl.MovePrevious());
            Assert.AreSame(catalog.Stages[0], preview.CurrentStage);
            Assert.AreEqual(0, preview.CurrentOrientation.QuarterTurns);
            Assert.AreEqual(0, storage.SaveCount, "미리보기 조작 중 진행도 저장이 호출되었습니다.");
            Assert.IsNull(manager.SelectedStageId);
            Assert.IsNull(manager.CurrentStage);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
        }
        yield return new ExitPlayMode();
    }

    #endregion
}
