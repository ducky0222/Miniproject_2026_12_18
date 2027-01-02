using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>플레이어가 막힌 방향을 밀 때 Push → Knockback 튕김 연출, 키 홀드 1회 제한과 즉시 캔슬을 검증합니다.</summary>
public sealed class PlayerBlockedPushTests
{
    #region Constants and Fields

    // 플레이어, 맵과 애니메이션 컨트롤러가 완비된 정식 PlayScene 경로입니다.
    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";

    #endregion

    #region Public Methods

    /// <summary>막힌 벽 입력 시 Push → Knockback → Idle 전이, 앞칸 흔들림 복원, 키 홀드 1회 제한과 반대 입력 캔슬을 확인합니다.</summary>
    /// <returns>플레이 모드 진입과 씬 로드를 기다립니다.</returns>
    [UnityTest]
    public IEnumerator PlaysPushToKnockbackOncePerHoldAndCancelsOnOtherDirection()
    {
        yield return new EnterPlayMode();
        var parameters = new LoadSceneParameters(LoadSceneMode.Single);
        var stage = CreateBlockedTestStage();
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            if (StageProgressManager.Instance)
                Object.DestroyImmediate(StageProgressManager.Instance.gameObject);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath, parameters);
            yield return null;

            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            var movement = Object.FindFirstObjectByType<Movement2D>();
            var player = movement.GetComponent<Player>();
            Assert.IsNotNull(map);
            Assert.IsNotNull(movement);
            Assert.IsNotNull(player);

            Assert.IsTrue(map.LoadStage(stage));
            // 먼저 오른쪽을 바라보도록 방향을 맞춘 뒤(회전 제외) 막힌 밀기를 검증합니다.
            player.ShowStep(CubeEdge.East, moved: false, pushed: false);
            var startPos = movement.transform.position;

            var updateStep = typeof(Movement2D).GetMethod("UpdateStep",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(updateStep);

            // 1. 막힌 동쪽 벽으로 입력: Push 단계 진입 및 앞쪽으로 미세 전진.
            updateStep.Invoke(movement, new object[] { Vector2.right, 0.016f });
            Assert.IsTrue(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Push, player.CurrentAction);
            Assert.AreEqual(Player.PlayerDirection.Right, player.CurrentDirection);

            updateStep.Invoke(movement, new object[] { Vector2.right, 0.06f });
            Assert.IsTrue(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Push, player.CurrentAction);
            Assert.Greater(movement.transform.position.x, startPos.x + 0.05f);

            // 2. Push 시간(0.10초) 경과 -> Knockback 반동 단계 전환.
            updateStep.Invoke(movement, new object[] { Vector2.right, 0.06f });
            Assert.IsTrue(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Knockback, player.CurrentAction);
            Assert.AreEqual(Player.PlayerDirection.Right, player.CurrentDirection);

            // 3. Recoil 시간(0.14초) 완료 -> Idle 및 원래 논리 좌표 복원, Undo 기록 없음.
            updateStep.Invoke(movement, new object[] { Vector2.right, 0.16f });
            Assert.IsFalse(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Idle, player.CurrentAction);
            Assert.LessOrEqual(Vector3.Distance(startPos, movement.transform.position), 0.002f);
            Assert.IsFalse(map.CanUndo);

            // 4. A안: 같은 방향키를 계속 누르고 있으면 다시 튕기지 않고 Idle을 유지합니다.
            updateStep.Invoke(movement, new object[] { Vector2.right, 0.05f });
            Assert.IsFalse(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Idle, player.CurrentAction);

            // 키를 떼었다가 다시 누르면 튕김 연출이 다시 시작됩니다.
            updateStep.Invoke(movement, new object[] { Vector2.zero, 0.016f });
            updateStep.Invoke(movement, new object[] { Vector2.right, 0.016f });
            Assert.IsTrue(movement.IsBumping);
            Assert.AreEqual(Player.PlayerAction.Push, player.CurrentAction);

            // 5. 튕김 연출 도중 반대 방향(왼쪽 빈칸) 입력 시 즉시 캔슬하고 새 방향 동작으로 전환합니다.
            updateStep.Invoke(movement, new object[] { Vector2.left, 0.016f });
            Assert.IsFalse(movement.IsBumping);
            Assert.IsTrue(movement.IsTurning || player.CurrentDirection == Player.PlayerDirection.Left);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
            Object.DestroyImmediate(stage);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>키를 놓지 않고 배치를 바꾸면 이전 벽 판정을 버리고 동쪽 면으로 건너간 뒤 복귀할 수 있습니다.</summary>
    /// <returns>정식 플레이 씬을 로드하고 검증이 끝나면 편집 모드로 돌아갑니다.</returns>
    [UnityTest]
    public IEnumerator HeldDirectionAfterReloadCrossesEdgeAndCanUndo()
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PlayScenePath,
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        var stage = CreateBlockedTestStage();
        try
        {
            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            var movement = Object.FindFirstObjectByType<Movement2D>();
            var player = movement.GetComponent<Player>();
            var update = typeof(Movement2D).GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(update);
            void HoldRight(float seconds) => update.Invoke(movement, new object[] { Vector2.right, seconds });

            Assert.IsTrue(map.LoadStage(stage));
            player.ShowStep(CubeEdge.East, false, false);
            HoldRight(0.016f);
            Assert.IsTrue(movement.IsBumping);
            HoldRight(0.12f);
            HoldRight(0.16f);
            HoldRight(0.016f);
            Assert.IsFalse(movement.IsBumping);
            Assert.IsFalse(map.CanUndo);

            // 임시 데이터의 플레이어를 앞면 오른쪽 가장자리로 옮깁니다.
            var data = new SerializedObject(stage);
            var cells = data.FindProperty("_cells");
            cells.GetArrayElementAtIndex(12).FindPropertyRelative("_occupant").intValue = (int)MapObjectType.None;
            cells.GetArrayElementAtIndex(14).FindPropertyRelative("_occupant").intValue = (int)MapObjectType.Player;
            data.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(map.LoadStage(stage));
            player.ShowStep(CubeEdge.East, false, false);
            var origin = movement.transform.position;
            for (int i = 0; i < 180 && !map.CanUndo; i++) HoldRight(0.01f);
            Assert.IsTrue(map.CanUndo);
            Assert.AreEqual(FaceType.Right, map.CurrentFace);
            map.UndoStep();
            Assert.AreEqual(FaceType.Front, map.CurrentFace);
            Assert.IsFalse(map.CanUndo);
            Assert.Less(Vector3.Distance(origin, movement.transform.position), 0.002f);
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    /// <summary>중앙(2,2)에 플레이어, 동쪽(3,2)에 고정 벽, 서쪽(1,2)을 빈칸으로 둔 테스트 스테이지를 생성합니다.</summary>
    /// <returns>임시 StageData 인스턴스입니다.</returns>
    private static StageData CreateBlockedTestStage()
    {
        var stage = ScriptableObject.CreateInstance<StageData>();
        var so = new SerializedObject(stage);
        var cells = so.FindProperty("_cells");
        for (int i = 0; i < cells.arraySize; i++)
        {
            var type = i switch
            {
                12 => MapObjectType.Player,
                13 => MapObjectType.StaticWall,
                0 => MapObjectType.Npc,
                4 => MapObjectType.Goal,
                _ => MapObjectType.None
            };
            var cell = cells.GetArrayElementAtIndex(i);
            cell.FindPropertyRelative("_occupant").intValue = (int)type;
            cell.FindPropertyRelative("_subtype").intValue = 0;
        }
        so.FindProperty("_npcStartDirection").intValue = (int)CubeEdge.East;
        so.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }

    #endregion
}
