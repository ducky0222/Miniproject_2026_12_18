using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Utilities;

/// <summary>기존 Utility 호출부가 의존하는 대기 객체와 카메라의 수명을 검사합니다.</summary>
public sealed class UtilityTests
{
    /// <summary>같은 시간의 일반 대기만 공유하고 실시간 대기는 각각 독립적으로 둡니다.</summary>
    [Test]
    public void WaitsShareOnlyMatchingScaledDurations()
    {
        var wait = Utility.GetWaitForSeconds(0.05f);
        Assert.AreSame(wait, Utility.GetWaitForSeconds(0.05f));
        Assert.AreNotSame(wait, Utility.GetWaitForSeconds(0.1f));
        Assert.AreNotSame(Utility.GetWaitForSecondsRealtime(1f), Utility.GetWaitForSecondsRealtime(1f));
    }

    /// <summary>기존 소유자 파괴 후에도 새 카메라를 사용하고 마지막 소유자 파괴 시 참조를 해제합니다.</summary>
    [UnityTest]
    public IEnumerator PlaySceneCameraFollowsLatestOwner()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Assets/Scenes/MainStream/PlayScene.unity");
        yield return null;
        var previous = Object.FindFirstObjectByType<Utility>();
        Assert.IsNotNull(previous);
        Assert.IsNotNull(Camera.main);
        Assert.AreSame(Camera.main, Utility.MainCamera);
        Assert.AreEqual(Camera.main.WorldToScreenPoint(Vector3.zero), Utility.GetViewportPoint(Vector3.zero));
        var owner = new GameObject("카메라 등록 검증");
        owner.AddComponent<Utility>();
        Object.Destroy(previous);
        yield return null;
        Assert.AreSame(Camera.main, Utility.MainCamera);
        Object.Destroy(owner);
        yield return null;
        Assert.IsNull(Utility.MainCamera);
        yield return new ExitPlayMode();
    }
}
