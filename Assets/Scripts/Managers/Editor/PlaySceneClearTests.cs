using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>실제 NPC가 목표에 도착한 뒤 진행 기록 저장, 다음 스테이지 전환과 다시하기를 검증합니다.</summary>
public sealed class PlaySceneClearTests
{
    #region Constants and Fields

    // 빌드 목록에 등록하기 전에도 정식 PlayScene을 명시적으로 실행합니다.
    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";

    /// <summary>실제 JSON 저장소를 감싸 저장 실패와 재시도 조건을 재현합니다.</summary>
    private sealed class FaultInjectableRepository : ISaveRepository
    {
        // 정상 구간에서는 임시 폴더의 실제 JSON 파일을 그대로 읽고 씁니다.
        private readonly JsonSaveRepository _inner;
        // true인 동안 Save 호출에서 IOException을 발생시킵니다.
        public bool FailSave;
        // 실제 저장 시도 횟수를 기록합니다.
        public int SaveAttempts;

        /// <summary>임시 폴더를 사용하는 실제 JSON 저장소를 감쌉니다.</summary>
        /// <param name="directory">테스트 전용 임시 폴더 경로입니다.</param>
        public FaultInjectableRepository(string directory) => _inner = new JsonSaveRepository(directory);

        /// <summary>임시 폴더의 기록을 그대로 불러옵니다.</summary>
        /// <param name="catalog">스테이지 목록입니다.</param>
        /// <returns>복원된 진행 서비스입니다.</returns>
        public StageProgressService Load(StageCatalog catalog) => _inner.Load(catalog);

        /// <summary>실패 플래그가 켜져 있으면 저장 예외를 발생시키고 꺼져 있으면 디스크에 저장합니다.</summary>
        /// <param name="progress">저장할 진행 서비스입니다.</param>
        public void Save(StageProgressService progress)
        {
            SaveAttempts++;
            if (FailSave) throw new IOException("테스트용 저장 실패");
            _inner.Save(progress);
        }
    }

    #endregion

    #region Public Methods

    /// <summary>직접 실행을 격리하고 정식 입장의 성공을 한 번만 저장하는지 확인합니다.</summary>
    /// <returns>플레이 모드 진입, 씬 로드와 NPC 이동을 기다립니다.</returns>
    [UnityTest]
    public IEnumerator SavesOnlyConfirmedEntry()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
        Assert.IsNull(Object.FindFirstObjectByType<PlaySceneController>());

        var directory = CreateTempDirectory();
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset"));
        var stage = CloneStageAt(catalog, 0, solvable: true);
        try
        {
            var manager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(manager.TrySelectStage(stage.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);

            var controller = Object.FindFirstObjectByType<PlaySceneController>();
            Assert.IsNotNull(controller);
            Assert.AreSame(stage, controller.CurrentStage);
            Assert.IsFalse(controller.HasNextStage);
            var map = controller.GetComponent<PlayableCubemap>();
            int completed = 0;
            controller.ClearCompleted += cleared =>
            {
                var restored = new JsonSaveRepository(directory).Load(catalog);
                Assert.AreSame(stage, cleared);
                Assert.AreEqual(StageProgressState.Cleared, restored.GetState(stage.StageId));
                Assert.IsTrue(restored.CanEnter("STAGE-02"));
                Assert.IsFalse(restored.CanEnter("STAGE-03"));
                completed++;
            };
            controller.enabled = false;
            controller.enabled = true;
            // 등장 애니메이션의 재생 속도와 무관하게 초기 배치에서 성공 처리를 검증합니다.
            map.RestartStage();
            Assert.IsTrue(map.StartNpc(), $"NPC 시작 실패. 상태 {GameStateManager.Instance.CurrentState}, 시작 가능 {map.CanStartNpc}");
            TickNpcOnce(map, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.AreEqual(1, completed, manager.LastError);
            Assert.IsFalse(manager.HasUnsavedChanges);
            Assert.IsTrue(controller.HasNextStage);
            Assert.AreSame(catalog.Stages[1], controller.GetNextStage());
        }
        finally
        {
            CleanupManagerAndDirectory(directory);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>자연 프레임 재생으로 클리어, 다시하기·재클리어, 저장 실패 차단·재시도, 다음 스테이지 전환과 디스크 영속성을 검증합니다.</summary>
    /// <returns>플레이 모드 진입, 씬 로드와 자연 프레임 NPC 진행을 기다립니다.</returns>
    [UnityTest]
    public IEnumerator NextStageRestartRetrySaveAndNaturalFlow()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var directory = CreateTempDirectory();
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset"));
        var stage1 = CloneStageAt(catalog, 0, solvable: true);
        var stage2 = CloneStageAt(catalog, 1, solvable: true);
        var storage = new FaultInjectableRepository(directory);
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            var manager = CreateManager(catalog, storage);
            Assert.IsTrue(manager.TrySelectStage(stage1.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);

            var controller = Object.FindFirstObjectByType<PlaySceneController>();
            Assert.IsNotNull(controller);
            var map = controller.GetComponent<PlayableCubemap>();
            int completed = 0;
            int failed = 0;
            StageData lastCleared = null;
            controller.ClearCompleted += cleared => { completed++; lastCleared = cleared; };
            controller.SaveFailed += _ => failed++;

            // 1. 자연 프레임으로 NPC 등장 완료를 기다린 뒤 출발해 도착까지 프레임 단위로 진행합니다.
            yield return WaitUntilNatural(() => map.CanStartNpc, 5f,
                () => $"STAGE-01 NPC 등장 완료 대기 시간 초과 (time={Time.time:F3}, frames={Time.frameCount}, state={GameStateManager.Instance.CurrentState}, restarting={map.IsNpcRestarting}, canAccept={map.CanAcceptStep}, canStart={map.CanStartNpc})");
            Assert.IsTrue(map.StartNpc(), "STAGE-01 자연 프레임 NPC 시작 실패");
            yield return WaitUntilNatural(() => GameStateManager.Instance.CurrentState == GameState.Cleared, 5f,
                () => $"STAGE-01 자연 프레임 NPC 도착 대기 시간 초과 (time={Time.time:F3}, frames={Time.frameCount}, state={GameStateManager.Instance.CurrentState})");

            Assert.AreEqual(1, completed, manager.LastError);
            Assert.AreSame(stage1, lastCleared);
            Assert.AreEqual(1, storage.SaveAttempts);
            Assert.IsTrue(controller.HasNextStage);
            Assert.AreSame(stage2, controller.GetNextStage());

            // 2. 다시하기 후 기록을 유지한 채 재클리어해도 중복 저장 없이 ClearCompleted가 동작해야 합니다.
            Assert.IsTrue(controller.TryRestartStage());
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
            Assert.AreSame(stage1, controller.CurrentStage);
            Assert.AreSame(stage1, manager.CurrentStage);
            Assert.IsFalse(map.CanUndo);
            Assert.IsTrue(map.StartNpc());
            TickNpcOnce(map, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.AreEqual(2, completed);
            Assert.AreEqual(1, storage.SaveAttempts, "이미 클리어한 스테이지 재클리어 시 중복 저장이 발생했습니다.");

            // 3. 같은 씬에서 STAGE-02로 전환하면 맵, 진행 관리자, 컨트롤러, Undo 기록이 모두 갱신되어야 합니다.
            Assert.IsTrue(controller.TryLoadNextStage());
            Assert.AreEqual(GameState.Placement, GameStateManager.Instance.CurrentState);
            Assert.AreSame(stage2, controller.CurrentStage);
            Assert.AreSame(stage2, manager.CurrentStage);
            Assert.AreSame(stage2, map.CurrentStage);
            Assert.AreEqual("STAGE-02", map.BoardTitle);
            Assert.IsFalse(map.CanUndo);
            Assert.IsFalse(controller.HasNextStage);

            // 4. STAGE-02 클리어 시 저장 실패를 유도해 다음 전환 차단을 확인하고, 재시도 성공 후 전환 가능해지는지 검증합니다.
            storage.FailSave = true;
            map.RestartStage();
            Assert.IsTrue(map.StartNpc());
            TickNpcOnce(map, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.AreEqual(1, failed);
            Assert.AreEqual(2, completed);
            Assert.IsTrue(controller.HasUnsavedChanges);
            Assert.IsFalse(controller.HasNextStage);
            Assert.IsFalse(controller.TryLoadNextStage());
            Assert.IsFalse(controller.TryPrepareLeave());

            storage.FailSave = false;
            Assert.IsTrue(controller.RetrySave());
            Assert.AreEqual(3, completed);
            Assert.AreSame(stage2, lastCleared);
            Assert.IsFalse(controller.HasUnsavedChanges);
            Assert.IsTrue(controller.HasNextStage);
            Assert.AreSame(catalog.Stages[2], controller.GetNextStage());

            // 5. 새 저장소로 디스크를 다시 읽어 재실행 후 영속성을 확인합니다.
            var reloaded = new JsonSaveRepository(directory).Load(catalog);
            Assert.AreEqual(StageProgressState.Cleared, reloaded.GetState("STAGE-01"));
            Assert.AreEqual(StageProgressState.Cleared, reloaded.GetState("STAGE-02"));
            Assert.AreEqual(StageProgressState.Unlocked, reloaded.GetState("STAGE-03"));
            Assert.AreEqual(StageProgressState.Locked, reloaded.GetState("STAGE-04"));
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
            CleanupManagerAndDirectory(directory);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>다음 스테이지 로드 실패 시 롤백과 마지막 스테이지의 다음 버튼 차단·이탈 정리를 검증합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator RollbacksFailedNextLoadAndHandlesLastStage()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var directory = CreateTempDirectory();
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset"));
        var stage1 = CloneStageAt(catalog, 0, solvable: true);
        // 플레이어를 비워 LoadStage 검증 실패를 유도합니다.
        CloneStageAt(catalog, 1, solvable: false);
        var lastIndex = catalog.Stages.Count - 1;
        var lastStage = CloneStageAt(catalog, lastIndex, solvable: true);
        try
        {
            var manager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(manager.TrySelectStage(stage1.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);

            var controller = Object.FindFirstObjectByType<PlaySceneController>();
            var map = controller.GetComponent<PlayableCubemap>();
            map.RestartStage();
            Assert.IsTrue(map.StartNpc());
            TickNpcOnce(map, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(controller.HasNextStage);

            // 잘못된 다음 스테이지 로드 실패 시 요청과 로딩 잠금이 정리되고 직전 입장이 유지되어야 합니다.
            LogAssert.Expect(LogType.Error, "플레이어를 한 명 배치하세요.");
            LogAssert.Expect(LogType.Error, "다음 스테이지 배치를 확정하지 못했습니다.");
            Assert.IsFalse(controller.TryLoadNextStage());
            Assert.AreSame(stage1, controller.CurrentStage);
            Assert.AreSame(stage1, manager.CurrentStage);
            Assert.IsNull(manager.SelectedStageId);
            Assert.IsTrue(controller.TryPrepareLeave());
            Assert.IsNull(manager.CurrentStage);

            // 마지막 스테이지까지 해금된 기록을 저장한 뒤 재입장해 다음 스테이지가 비활성화되는지 검증합니다.
            var fullProgress = new StageProgressService(catalog);
            for (int i = 0; i < lastIndex; i++)
                Assert.IsTrue(fullProgress.TryClear(catalog.Stages[i].StageId));
            new JsonSaveRepository(directory).Save(fullProgress);

            CleanupManagerOnly();
            var lastManager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(lastManager.TrySelectStage(lastStage.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);

            var lastController = Object.FindFirstObjectByType<PlaySceneController>();
            var lastMap = lastController.GetComponent<PlayableCubemap>();
            int lastCompleted = 0;
            lastController.ClearCompleted += _ => lastCompleted++;
            lastMap.RestartStage();
            Assert.IsTrue(lastMap.StartNpc());
            TickNpcOnce(lastMap, 1f);
            Assert.AreEqual(GameState.Cleared, GameStateManager.Instance.CurrentState);
            Assert.AreEqual(1, lastCompleted, lastManager.LastError);
            Assert.IsFalse(lastController.HasNextStage);
            Assert.IsNull(lastController.GetNextStage());
            Assert.IsFalse(lastController.TryLoadNextStage());
            Assert.IsTrue(lastController.TryPrepareLeave());
            Assert.IsNull(lastManager.CurrentStage);

            var reloaded = new JsonSaveRepository(directory).Load(catalog);
            Assert.AreEqual(StageProgressState.Cleared, reloaded.GetState(lastStage.StageId));
        }
        finally
        {
            CleanupManagerAndDirectory(directory);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>첫 입장에 실패하면 저장 권한과 로딩 잠금이 남지 않고 올바른 맵으로 다시 입장할 수 있습니다.</summary>
    [UnityTest]
    public IEnumerator FailedInitialEntryReleasesSelectionAndAllowsRetry()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var directory = CreateTempDirectory();
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/GameData/StageCatalog.asset"));
        var invalid = CloneStageAt(catalog, 0, solvable: false);
        StageData valid = null;
        try
        {
            CleanupManagerOnly();
            var manager = CreateManager(catalog, new JsonSaveRepository(directory));
            Assert.IsTrue(manager.TrySelectStage(invalid.StageId));
            LogAssert.Expect(LogType.Error, "플레이어를 한 명 배치하세요.");
            LogAssert.Expect(LogType.Error, "선택한 스테이지의 초기 배치를 확정하지 못했습니다.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            Assert.IsNull(manager.SelectedStageId);
            Assert.IsNull(manager.CurrentStage);
            Assert.IsNull(Object.FindFirstObjectByType<PlayableCubemap>().CurrentStage);
            Assert.IsNull(Object.FindFirstObjectByType<PlaySceneController>());

            valid = CloneStageAt(catalog, 0, solvable: true);
            Assert.IsTrue(manager.TrySelectStage(valid.StageId));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            Assert.AreSame(valid, manager.CurrentStage);
            Assert.AreSame(valid, Object.FindFirstObjectByType<PlaySceneController>().CurrentStage);
            Assert.IsNull(manager.SelectedStageId);
        }
        finally
        {
            CleanupManagerAndDirectory(directory);
            Object.DestroyImmediate(invalid);
            if (valid) Object.DestroyImmediate(valid);
            Object.DestroyImmediate(catalog);
        }
        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    /// <summary>테스트용 임시 폴더 경로를 생성합니다.</summary>
    /// <returns>고유한 임시 폴더 절대 경로입니다.</returns>
    private static string CreateTempDirectory() =>
        Path.Combine(Path.GetTempPath(), "PlayClear-" + System.Guid.NewGuid());

    /// <summary>지정한 저장소로 초기화된 StageProgressManager 인스턴스를 생성합니다.</summary>
    /// <param name="catalog">테스트용 카탈로그 복제본입니다.</param>
    /// <param name="repository">이번 테스트에 사용할 저장소입니다.</param>
    /// <returns>초기화 및 활성화된 진행 관리자입니다.</returns>
    private static StageProgressManager CreateManager(StageCatalog catalog, ISaveRepository repository)
    {
        var root = new GameObject("클리어 저장 검증");
        root.SetActive(false);
        var manager = root.AddComponent<StageProgressManager>();
        Assert.IsTrue(manager.TryInitialize(catalog, repository));
        root.SetActive(true);
        return manager;
    }

    /// <summary>카탈로그의 지정 순번 스테이지를 복제해 테스트용 배치를 구성합니다.</summary>
    /// <param name="catalog">실제 목록을 복제한 카탈로그입니다.</param>
    /// <param name="index">교체할 스테이지 순번입니다.</param>
    /// <param name="solvable">true이면 한 칸 직진 도착 배치, false이면 플레이어 누락 배치를 만듭니다.</param>
    /// <returns>카탈로그에 연결된 스테이지 복제본입니다.</returns>
    private static StageData CloneStageAt(StageCatalog catalog, int index, bool solvable)
    {
        var stage = Object.Instantiate(catalog.Stages[index]);
        stage.name = catalog.Stages[index].name;
        var data = new SerializedObject(stage);
        var cells = data.FindProperty("_cells");
        for (int i = 0; i < cells.arraySize; i++)
        {
            var cell = cells.GetArrayElementAtIndex(i);
            var type = solvable
                ? i switch
                {
                    6 => MapObjectType.Player,
                    12 => MapObjectType.Npc,
                    13 => MapObjectType.Goal,
                    _ => MapObjectType.None
                }
                : MapObjectType.None;
            cell.FindPropertyRelative("_occupant").intValue = (int)type;
            cell.FindPropertyRelative("_subtype").intValue = 0;
        }
        data.FindProperty("_npcStartDirection").intValue = (int)CubeEdge.East;
        data.ApplyModifiedPropertiesWithoutUndo();
        var list = new SerializedObject(catalog);
        list.FindProperty("_stages").GetArrayElementAtIndex(index).objectReferenceValue = stage;
        list.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }

    /// <summary>기존 GameplayChecks처럼 고정 시간으로 실제 NPC 이동과 도착 판정을 진행합니다.</summary>
    /// <param name="map">진행 중인 플레이 맵입니다.</param>
    /// <param name="seconds">경과시킬 초입니다.</param>
    private static void TickNpcOnce(PlayableCubemap map, float seconds)
    {
        var tick = typeof(PlayableCubemap).GetMethod("TickNpc",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(tick);
        tick.Invoke(map, new object[] { seconds });
    }

    /// <summary>실제 Update 프레임을 진행하며 조건이 충족될 때까지 대기합니다.</summary>
    /// <param name="predicate">종료 조건입니다.</param>
    /// <param name="timeoutSeconds">최대 대기 시간(초)입니다.</param>
    /// <param name="timeoutMessage">초과 시 출력할 실패 메시지 생성기입니다.</param>
    /// <returns>조건 충족 또는 시간 초과까지 프레임을 양보합니다.</returns>
    private static IEnumerator WaitUntilNatural(System.Func<bool> predicate, float timeoutSeconds, System.Func<string> timeoutMessage)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSeconds;
        while (!predicate())
        {
            if (Time.realtimeSinceStartup > deadline) Assert.Fail(timeoutMessage());
            yield return null;
        }
    }

    /// <summary>DontDestroyOnLoad에 남아 있는 진행 관리자를 정리합니다.</summary>
    private static void CleanupManagerOnly()
    {
        if (StageProgressManager.Instance)
            Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
    }

    /// <summary>테스트 중 생성한 진행 관리자와 임시 저장 폴더를 정리합니다.</summary>
    /// <param name="directory">삭제할 임시 폴더 경로입니다.</param>
    private static void CleanupManagerAndDirectory(string directory)
    {
        CleanupManagerOnly();
        if (!Directory.Exists(directory)) return;
        foreach (string name in new[] { "progress.json", "progress.backup.json", "progress.tmp" })
            File.Delete(Path.Combine(directory, name));
        Directory.Delete(directory);
    }

    #endregion
}
