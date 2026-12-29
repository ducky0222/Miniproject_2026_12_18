#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using View = CubePreviewController.View;

/// <summary>기존 씬의 배치를 건드리지 않고 별도의 일반 모드 맵에서 공통 게임 흐름을 검증합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    /// <summary>모든 출발 화면에서 각 목적지까지의 최소 거리와 복귀 방향을 대조합니다.</summary>
    /// <returns>검증한 화면 조합 수입니다.</returns>
    public static int VerifyPreviewPaths()
    {
        var views = new View[24];
        var distances = new int[24, 24];
        for (int i = 0; i < 24; i++)
        {
            views[i] = new View((FaceType)(i / 4), new CubeOrientation(i % 4));
            for (int j = 0; j < 24; j++) distances[i, j] = i == j ? 0 : 100;
            for (int d = 0; d < 4; d++) distances[i, views[i].Step((CubeEdge)d).Index] = 1;
        }
        // 실제 복귀 탐색과 독립적인 플로이드 워셜 알고리즘으로 최소 거리를 계산합니다.
        for (int k = 0; k < 24; k++)
            for (int i = 0; i < 24; i++)
                for (int j = 0; j < 24; j++)
                    distances[i, j] = Math.Min(distances[i, j], distances[i, k] + distances[k, j]);
        foreach (var start in views)
            foreach (var goal in views)
            {
                var current = start;
                for (int i = 0; i < distances[start.Index, goal.Index]; i++)
                    current = current.Step(CubePreviewController.FirstStep(current, goal));
                if (current.Index != goal.Index) throw new InvalidOperationException("최단 경로 복귀 실패");
            }
        return views.Length * views.Length;
    }

    /// <summary>여러 맵 중 테스트 입력이 활성화된 맵만 선택합니다.</summary>
    /// <returns>예제를 실행할 수 있는 맵이 없으면 null입니다.</returns>
    private static PlayableCubemap FindTestMap()
    {
        foreach (var map in FindObjectsByType<PlayableCubemap>(FindObjectsSortMode.None))
            if (map._testMode != TestMode.None) return map;
        return null;
    }

    /// <summary>실행 중인 맵의 카탈로그로 일반 모드, 기존 예제 및 커스텀 맵을 함께 검사합니다.</summary>
    [MenuItem("Tools/Test JW/공통 게임 로직 검증")]
    private static void CheckGameplayMenu() => Debug.Log(VerifyGameplay());

    /// <summary>임시 맵 두 개를 만들고 검증이 끝나면 함께 정리합니다.</summary>
    /// <returns>일반 모드와 테스트 모드에서 통과한 항목입니다.</returns>
    public static string VerifyGameplay() => VerifyTemporaryMaps(npcOnly: false);

    /// <summary>실제 진행 상태를 건드리지 않고 독립된 맵으로 회귀 검사를 수행합니다.</summary>
    /// <param name="npcOnly">NPC 메뉴에서 호출하면 NPC 예제만 검사합니다.</param>
    /// <returns>완료한 검사 목록입니다.</returns>
    private static string VerifyTemporaryMaps(bool npcOnly)
    {
        var source = FindFirstObjectByType<PlayableCubemap>();
        if (!Application.isPlaying || !source || !source._objectPool)
            throw new InvalidOperationException("PlayableCubemap이 연결된 씬을 실행하세요.");
        var sample = ScriptableObject.CreateInstance<StageData>();
        var root = new GameObject("공통 게임 로직 검증");
        root.SetActive(false);
        try
        {
            using var data = new SerializedObject(sample);
            var cells = data.FindProperty("_cells");
            Put(12, MapObjectType.Npc);
            Put(15, MapObjectType.Player);
            Put(16, MapObjectType.Item, (int)ItemType.Water);
            Put(17, MapObjectType.Dig, (int)DigType.Caldron);
            Put(22, MapObjectType.Goal);
            data.FindProperty("_npcStartDirection").intValue = (int)CubeEdge.North;
            data.ApplyModifiedPropertiesWithoutUndo();

            var normal = CreateMap(false);
            normal.gameObject.AddComponent<CubePreviewController>();
            var test = CreateMap(true);
            root.SetActive(true);
            if (npcOnly) return VerifyNpc(test);
            if (!normal.IsNpcRestarting || normal.CanAcceptStep || normal.CanStartNpc)
                throw new InvalidOperationException("최초 시작 NPC 등장 중 입력 차단 실패");
            normal.CompleteNpcRestart();
            normal.CheckPreview();
            normal.CheckNormalStage();
            return $"일반 모드 검증 완료, {VerifyNpc(test)}, {VerifyExamples(test)}";

            PlayableCubemap CreateMap(bool examples)
            {
                var host = new GameObject("검증용 맵");
                host.transform.SetParent(root.transform, false);
                var map = host.AddComponent<PlayableCubemap>();
                map._stage = sample;
                map._enableTestMode = examples;
                map._tileSprite = source._tileSprite;
                map._tileMaterial = source._tileMaterial;
                map._objectPool = host.AddComponent<MapObjectPool>();
                EditorUtility.CopySerialized(source._objectPool, map._objectPool);
                var player = new GameObject("검증용 플레이어", typeof(SpriteRenderer), typeof(Movement2D));
                player.transform.SetParent(host.transform, false);
                map._player = player.GetComponent<Movement2D>();
                return map;
            }

            void Put(int index, MapObjectType type, int subtype = 0)
            {
                var cell = cells.GetArrayElementAtIndex(index);
                cell.FindPropertyRelative("_occupant").intValue = (int)type;
                cell.FindPropertyRelative("_subtype").intValue = subtype;
            }
        }
        finally
        {
            root.SetActive(false);
            Destroy(root);
            Destroy(sample);
        }
    }

    /// <summary>임시 맵에서 회전 중 입력 차단과 예약 복귀, 재시작 정리를 검사합니다.</summary>
    private void CheckPreview()
    {
        var board = _interaction;
        var position = _player.transform.position;
        var face = CurrentFace;
        _preview.RotateUp();
        _preview.RotateRight();
        if (!_preview.IsPreviewing || StartNpc() || TryBeginStep(Vector2.right, 4f, out _))
            throw new InvalidOperationException("관찰 중 이동 차단 실패");
        _preview.TickPreview(_transition.Duration);
        _preview.RotateLeft();
        _preview.RestorePreview();
        for (int i = 0; i < 3; i++) _preview.TickPreview(_transition.Duration);
        if (_preview.IsPreviewing || !CanStartNpc || board != _interaction || CurrentFace != face ||
            !_faces[(int)face].gameObject.activeSelf || _player.transform.position != position ||
            !_player.GetComponent<SpriteRenderer>().enabled)
            throw new InvalidOperationException("관찰 종료 후 보드 복원 실패");
        _preview.RotateDown();
        _preview.TickPreview(_transition.Duration * 0.5f);
        RestartStage();
        if (_preview.IsPreviewing || !CanStartNpc) throw new InvalidOperationException("관찰 중 초기화 실패");
    }

    /// <summary>북쪽 진행, 함정 사망, 배치 수정, 성공, 복귀 및 최초 배치 복원을 순서대로 검사합니다.</summary>
    private void CheckNormalStage()
    {
        var successes = 0;
        StageCleared += () => successes++;
        Check(CanStartNpc && StartNpc() && _run.Direction == CubeEdge.North, "초기 방향");
        TickNpc(1f);
        Check(_run.State == NpcState.Trapped, "함정 진입");
        // 게임 시간만으로는 Animator가 진행되지 않으므로 방향 전환 두 번과 사망 클립을 각각 평가합니다.
        var animator = _actor.GetComponent<Animator>();
        for (int i = 0; i < 3 && _run != null; i++)
        {
            animator.Update(0.01f);
            animator.Update(Mathf.Max(1f, animator.GetCurrentAnimatorStateInfo(0).length));
            TickNpc(1f);
        }
        Check(IsNpcRestarting && !CanStartNpc, "사망 복구 등장 중 입력 차단");
        CompleteNpcRestart();
        Check(CanStartNpc && successes == 0 && _interaction.Player == 15, "실패 복구");
        Check(TryBeginStep(Vector2.right, 4f, out var duration) && !StartNpc(), "이동 중 출발 차단");
        AnimateStep(duration, AnimationCurve.Linear(0, 0, 1, 1));
        FinishStep(animate: false);
        Check(_interaction.Cells[17] == InteractionPiece.Dirt, "물과 불구덩이 반응");
        RequestNpcStart();
        Check(CanRestoreRun && !StartNpc(), "중복 출발 차단");
        TickNpc(1f);
        TickNpc(1f);
        TickNpc(1f);
        Check(successes == 1 && _run.State == NpcState.Cleared, "목표 도착과 성공 이벤트");
        RestoreRun();
        Check(CanStartNpc && _interaction.Player == 16 && _interaction.Cells[17] == InteractionPiece.Dirt, "배치 유지");
        RestartStage();
        Check(CanStartNpc && _interaction.Player == 15 && _interaction.Cells[17] == InteractionPiece.Pit, "초기화");
        return;

        void Check(bool ok, string step)
        {
            if (!ok || _testMode != TestMode.None)
                throw new InvalidOperationException($"일반 모드 검증 실패 · {step}");
        }
    }

    #endregion
}
#endif
