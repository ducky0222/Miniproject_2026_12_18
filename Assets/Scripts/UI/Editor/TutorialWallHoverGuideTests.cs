using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>01.Tutorial에서 WASD 첫 이동 후 막힌 오브젝트 밀기 실패 시 최우선 호버 안내와 복귀·생략 동작을 검증합니다.</summary>
public sealed class TutorialWallHoverGuideTests
{
    #region PlayMode Tests

    /// <summary>벽 밀기 실패 시 RotationDelay를 인터럽트해 WallHoverHint를 우선 표시하고, 실제 호버 힌트 표시 후 복귀하는지 검증합니다.</summary>
    [UnityTest]
    public IEnumerator BlockedPushAfterFirstMove_InterruptsAndResumesAfterTooltipShown()
    {
        yield return new EnterPlayMode();
        bool prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;

        try
        {
            var load = SceneManager.LoadSceneAsync("PlayScene");
            while (load != null && !load.isDone) yield return null;
            yield return null;

            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            var wallHover = map.GetComponent<TutorialWallHoverGuide>();
            var tooltip = Object.FindFirstObjectByType<ObjectHoverTooltip>();
            Assert.IsNotNull(wallHover, "PlayableCubemap에 TutorialWallHoverGuide가 부착되어야 합니다.");
            Assert.IsNotNull(tooltip, "PlayScene에 ObjectHoverTooltip이 있어야 합니다.");

            // 1. 위로 1칸 이동해 일반 벽 바로 아래에 도달 (RotationDelay 진입)
            Assert.IsTrue(map.TryBeginStep(Vector2.up, 3f, out float dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;
            Assert.IsFalse(wallHover.IsShowing);

            // 2. 위쪽 일반 벽을 밀려다 실패 -> 즉시 최우선 WallHoverHint 표시
            map.PrepareBlockedBump(CubeEdge.North);
            yield return null;
            Assert.IsTrue(wallHover.IsShowing, "벽 밀기 실패 직후 호버 안내가 즉시 표시되어야 합니다.");

            var cursorObj = GameObject.Find("VirtualCursor");
            Assert.IsNotNull(cursorObj, "가상 마우스 커서가 생성되어야 합니다.");
            Assert.IsTrue(cursorObj.activeInHierarchy);

            // 3. 실제 호버 힌트 표시 시뮬레이션(대상 벽 위 1.1초 호버) -> 호버 안내 퇴장 확인
            int wallCell = StageData.GetIndex(FaceType.Front, 2, 4);
            var cam = Camera.main;
            Vector2 wallScreen = cam.WorldToScreenPoint(map.GetGuideCellWorldPosition(wallCell));
            tooltip.EvaluatePointer(wallScreen, 0.05f);
            tooltip.EvaluatePointer(wallScreen, 1.1f);
            Assert.IsTrue(tooltip.IsTooltipVisible, "일반 벽 위 1초 호버 시 실제 툴팁이 표시되어야 합니다.");

            yield return WaitSeconds(0.45f);
            Assert.IsFalse(wallHover.IsShowing, "호버 힌트 표시 후 가상 커서 안내가 퇴장해야 합니다.");

            // 4. 이미 호버 힌트를 띄워봤으므로 다시 벽에 부딪혀도 재표시되지 않아야 함
            map.PrepareBlockedBump(CubeEdge.North);
            yield return null;
            Assert.IsFalse(wallHover.IsShowing, "이미 완료한 호버 안내는 다시 표시되지 않아야 합니다.");

            // 5. 재시작 후 벽에 부딪히기 전에 먼저 호버 힌트를 띄워봤다면 부딪혀도 생략되어야 함
            map.RestartStage();
            yield return null;
            Assert.IsTrue(map.TryBeginStep(Vector2.up, 3f, out dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;

            tooltip.EvaluatePointer(new Vector2(-100f, -100f), 0.05f);
            tooltip.EvaluatePointer(wallScreen, 0.05f);
            tooltip.EvaluatePointer(wallScreen, 1.1f);
            Assert.IsTrue(tooltip.IsTooltipVisible);

            map.PrepareBlockedBump(CubeEdge.North);
            yield return null;
            Assert.IsFalse(wallHover.IsShowing, "벽에 부딪히기 전 이미 호버 힌트를 띄워봤다면 안내를 생략해야 합니다.");
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
        }

        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    private static IEnumerator WaitSeconds(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end)
            yield return null;
    }

    #endregion
}
