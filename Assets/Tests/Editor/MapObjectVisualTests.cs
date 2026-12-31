using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>실제 맵 프리팹의 대기 상태와 기본 이미지 연결을 검사합니다.</summary>
public sealed class MapObjectVisualTests
{
    #region Public Methods

    /// <summary>대기 또는 정지 상태에서 시작하고 모든 클립이 재생 가능한지 확인합니다.</summary>
    /// <param name="name">테스트 맵에서 사용하는 프리팹 이름입니다.</param>
    /// <param name="idle">반복 대기가 필요한 경우 true입니다.</param>
    [TestCase("Item_Fire", true)]
    [TestCase("Item_Water", true)]
    [TestCase("Item_Wind", true)]
    [TestCase("Item_Dirt", true)]
    [TestCase("Item_Grass", true)]
    [TestCase("Dig_Puddle", true)]
    [TestCase("Dig_FirePit", true)]
    [TestCase("Dig_Spikes", false)]
    [TestCase("Dig_Hole", false)]
    [TestCase("Wall_Tree", false)]
    [TestCase("Wall_Rock", false)]
    [TestCase("Wall_Ice", false)]
    public void PrefabHasVisualAndMatchingController(string name, bool idle)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Test_JW/{name}.prefab");
        Assert.IsNotNull(prefab.GetComponent<MapObject>());
        Assert.IsNotNull(prefab.GetComponent<MapObjectVisual>());
        Assert.IsNotNull(prefab.GetComponent<SpriteRenderer>().sprite);
        var controller = (AnimatorController)prefab.GetComponent<Animator>().runtimeAnimatorController;
        Assert.AreEqual($"Assets/animation/MapControllers/{name.Split('_')[1]}.controller",
            AssetDatabase.GetAssetPath(controller));
        var machine = controller.layers[0].stateMachine;
        Assert.AreEqual(idle ? "Idle" : "DefaultPose", machine.defaultState.name);
        if (name.StartsWith("Item_"))
        {
            var release = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/animation/Elements/Elements_Release.anim");
            Assert.IsNotNull(release);
            var states = System.Array.FindAll(machine.states, child => child.state.name == "ConsumeItem");
            Assert.AreEqual(1, states.Length, name);
            Assert.AreEqual(release, states[0].state.motion);
            Assert.IsFalse(release.isLooping);
        }
        foreach (var child in machine.states)
        {
            Assert.IsTrue(System.Enum.IsDefined(typeof(MapObjectAnimationType), child.state.name));
            Assert.IsNotNull(child.state.motion);
            Assert.AreEqual(child.state.name == "Idle", child.state.motion.isLooping);
        }
    }

    #endregion
}
