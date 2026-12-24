#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>기존 씬의 배치를 건드리지 않고 별도의 일반 모드 맵에서 공통 게임 흐름을 검증합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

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
    public static string VerifyGameplay()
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
            var test = CreateMap(true);
            root.SetActive(true);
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

    /// <summary>북쪽 진행, 함정 사망, 배치 수정, 성공, 복귀 및 최초 배치 복원을 순서대로 검사합니다.</summary>
    private void CheckNormalStage()
    {
        var successes = 0;
        StageCleared += () => successes++;
        Check(CanStartNpc && StartNpc() && _run.Direction == CubeEdge.North, "초기 방향");
        TickNpc(1f);
        Check(_run.State == NpcState.Trapped, "함정 진입");
        TickNpc(1f);
        Check(CanStartNpc && successes == 0 && _interaction.Player == 15, "실패 복구");
        Check(TryBeginStep(Vector2.right, 4f, out var duration) && !StartNpc(), "이동 중 출발 차단");
        AnimateStep(duration, AnimationCurve.Linear(0, 0, 1, 1));
        FinishStep();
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
