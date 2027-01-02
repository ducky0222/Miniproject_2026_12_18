using System.Collections;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>정식 플레이 씬의 오브젝트 카탈로그로 NPC 진행과 보드 표시를 함께 검증합니다.</summary>
public sealed class PlayableCubemapTests
{
    /// <summary>회전의 제자리 대기만 차감하고, 걷기와 겹치는 구간은 이동 시간에 포함합니다.</summary>
    [Test]
    public void TurnHoldConsumesOnlyItsShareAndFinishesOnce()
    {
        var npc = new NpcRunController();
        npc.BeginTurn(1f, 0.5f);
        Assert.IsFalse(npc.Advance(0.25f, out var finished));
        Assert.IsFalse(finished);
        Assert.AreEqual(0f, npc.Elapsed);
        Assert.IsTrue(npc.Advance(0.5f, out finished));
        Assert.IsFalse(finished);
        Assert.AreEqual(0.25f, npc.Elapsed);
        Assert.IsTrue(npc.Advance(0.25f, out finished));
        Assert.IsTrue(finished);
        Assert.IsTrue(npc.Advance(0.125f, out finished));
        Assert.IsFalse(finished);
        Assert.AreEqual(0.625f, npc.Elapsed);
        npc.ResetStep();
        Assert.AreEqual(0f, npc.Elapsed);
        Assert.AreEqual(0f, npc.TurnRemaining);
    }

    /// <summary>기존 검증 루틴을 별도 테스트 씬 없이 실행합니다.</summary>
    [UnityTest]
    public IEnumerator GameplayWithMainStreamCatalog()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Assets/Scenes/MainStream/PlayScene.unity");
        yield return null;
        Assert.IsNotEmpty(PlayableCubemap.VerifyGameplay());
        yield return new ExitPlayMode();
    }
}
