using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>실제 플레이 씬에서 연속 취소와 연출 중 취소가 원래 배치를 복구하는지 확인합니다.</summary>
public sealed class UndoHistoryTests
{
    /// <summary>이동 가능해진 장애물을 밀고 되돌린 뒤 다른 방향으로 이동해도 과거 이력이 유지됩니다.</summary>
    [UnityTest]
    public IEnumerator UndoRestoresMobileObstacleAndAllowsNewBranch()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Assets/Scenes/MainStream/PlayScene.unity");
        yield return null;
        var map = Object.FindFirstObjectByType<PlayableCubemap>();
        var stage = CreateStage(ItemType.Wind, InteractableWallType.Ice);
        try
        {
            Assert.IsTrue(map.LoadStage(stage));
            var initial = Board(map);
            int undone = 0;
            map.StepUndone += () => undone++;
            Step(map, Vector2.right);
            map.CompleteInteraction();
            var mobile = Board(map);
            Assert.IsTrue(mobile.Mobile[13]);
            Assert.IsNotEmpty(mobile.Pushed);
            Assert.IsNotEmpty(mobile.Events);
            Step(map, Vector2.right);
            map.CompleteInteraction();
            Assert.IsTrue(Board(map).Mobile[14]);
            map.UndoStep();
            Assert.AreSame(mobile, Board(map));
            Assert.IsEmpty(mobile.Pushed);
            Assert.IsEmpty(mobile.Events);
            Assert.IsTrue(mobile.Mobile[13]);
            Assert.AreEqual(InteractionPiece.Ice, mobile.Cells[13]);
            Assert.IsTrue(mobile.Goals[4]);
            Assert.AreEqual(12, mobile.Player);
            Step(map, Vector2.left);
            map.UndoStep();
            Assert.AreSame(mobile, Board(map));
            map.UndoStep();
            Assert.AreSame(initial, Board(map));
            Assert.AreEqual(InteractionPiece.Wind, initial.Cells[12]);
            Assert.IsFalse(initial.Mobile[13]);
            Assert.IsFalse(map.CanUndo);
            map.UndoStep();
            Assert.AreEqual(3, undone);
            Step(map, Vector2.right);
            map.CompleteInteraction();
            map.RestartStage();
            Assert.IsFalse(map.CanUndo);
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>연쇄 반응과 넉백을 취소하고 재실행한 뒤 일반 이동을 취소해도 넉백이 재생되지 않습니다.</summary>
    [UnityTest]
    public IEnumerator UndoDuringKnockbackAndAfterNextMove()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Assets/Scenes/MainStream/PlayScene.unity");
        yield return null;
        var map = Object.FindFirstObjectByType<PlayableCubemap>();
        var stage = CreateStage(ItemType.Water, InteractableWallType.Tree);
        try
        {
            Assert.IsTrue(map.LoadStage(stage));
            var initial = Board(map);
            Step(map, Vector2.right);
            Assert.IsTrue(map.IsInteractionPlaying && Board(map).HasKnockback);
            map.UndoStep();
            Assert.AreSame(initial, Board(map));
            Assert.IsFalse(map.IsInteractionPlaying);
            Step(map, Vector2.right);
            map.CompleteInteraction();
            var grown = Board(map);
            Assert.AreEqual(11, grown.Player);
            Step(map, Vector2.left);
            map.UndoStep();
            Assert.AreSame(grown, Board(map));
            Assert.IsFalse(grown.HasKnockback);
            Assert.IsEmpty(grown.Events);
            Assert.AreEqual(InteractionPiece.Tree, grown.Cells[12]);
            Assert.IsFalse(map.IsInteractionPlaying);
            map.UndoStep();
            Assert.AreSame(initial, Board(map));
            Assert.AreEqual(InteractionPiece.Water, initial.Cells[12]);
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>실제 이동 경로를 끝까지 진행하고 연쇄 연출은 호출자가 제어합니다.</summary>
    private static void Step(PlayableCubemap map, Vector2 direction)
    {
        Assert.IsTrue(map.TryBeginStep(direction, 4f, out var duration));
        map.AnimateStep(duration, AnimationCurve.Linear(0, 0, 1, 1));
        map.FinishStep();
    }

    /// <summary>취소 전후 같은 보드가 복원되는지 비교할 참조입니다.</summary>
    private static InteractionBoard Board(PlayableCubemap map) =>
        (InteractionBoard)typeof(PlayableCubemap).GetField("_interaction",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(map);

    /// <summary>원본 스테이지에 영향을 주지 않는 앞면의 원소와 장애물 조합을 만듭니다.</summary>
    private static StageData CreateStage(ItemType item, InteractableWallType wall)
    {
        var stage = ScriptableObject.CreateInstance<StageData>();
        using var data = new SerializedObject(stage);
        var cells = data.FindProperty("_cells");
        void Put(int index, MapObjectType type, int subtype = 0)
        {
            var cell = cells.GetArrayElementAtIndex(index);
            cell.FindPropertyRelative("_occupant").intValue = (int)type;
            cell.FindPropertyRelative("_subtype").intValue = subtype;
        }
        Put(0, MapObjectType.Npc);
        Put(4, MapObjectType.Goal);
        Put(11, MapObjectType.Player);
        Put(12, MapObjectType.Item, (int)item);
        Put(13, MapObjectType.InteractableWall, (int)wall);
        data.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }
}
