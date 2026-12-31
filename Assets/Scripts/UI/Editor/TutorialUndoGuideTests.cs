using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>01.Tutorial의 SPACE 복귀·직접 복귀 후 1초 뒤 뒤로가기 버튼 강조와 Z 키캡 퇴장 흐름을 검증합니다.</summary>
public sealed class TutorialUndoGuideTests
{
    #region Constants and Fields

    private const string PlayScenePath = "Assets/Scenes/MainStream/PlayScene.unity";

    #endregion

    #region PlayMode Tests

    /// <summary>SPACE 복귀 1초 후 뒤로가기 버튼 강조와 Z 키캡이 표시되고, 1회 Undo 시 퇴장하는지 검증합니다.</summary>
    [UnityTest]
    public IEnumerator SpaceReturn_ShowsUndoPulseAndZKeyAfterOneSecond_AndExitsOnUndo()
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
            var preview = Object.FindFirstObjectByType<CubePreviewController>();
            var undoGuide = map.GetComponent<TutorialUndoGuide>();
            Assert.IsNotNull(undoGuide, "PlayableCubemap에 TutorialUndoGuide가 부착되어야 합니다.");

            // 1. 첫 이동 확정
            Assert.IsTrue(map.TryBeginStep(Vector2.right, 3f, out float dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;

            // 2. 오른쪽 면 회전 -> SPACE 복귀
            preview.RotateRight();
            yield return WaitSeconds(0.55f);
            Assert.IsTrue(preview.IsPreviewing);
            preview.RestorePreview();

            // 복귀 완료까지 대기
            float deadline = Time.realtimeSinceStartup + 4f;
            while (preview.IsPreviewing)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("복귀 회전 시간 초과");
                yield return null;
            }
            yield return WaitSeconds(0.45f);
            // 복귀 직후(1초 미만)에는 아직 Undo 안내가 나타나지 않아야 함
            Assert.IsFalse(undoGuide.IsShowing, "복귀 후 1초 대기 중에는 Undo 안내가 먼저 뜨면 안 됩니다.");

            // 3. 총 1초 경과 후 버튼 반짝임 + Z 키캡 표시 확인
            yield return WaitSeconds(0.85f);
            Assert.IsTrue(undoGuide.IsShowing, "복귀 1초 후 뒤로가기 버튼 강조와 Z 키캡이 표시되어야 합니다.");

            var pulseObj = GameObject.Find("TutorialUndoPulse");
            var keyObj = GameObject.Find("TutorialUndoKeyZ");
            Assert.IsNotNull(pulseObj, "TutorialUndoPulse 오브젝트가 생성되어야 합니다.");
            Assert.IsNotNull(keyObj, "TutorialUndoKeyZ 오브젝트가 생성되어야 합니다.");
            Assert.IsTrue(pulseObj.GetComponent<Image>().enabled);
            Assert.IsTrue(keyObj.activeSelf);

            // 4. Undo 버튼 클릭 1회 -> 즉시 반짝임 종료 및 0.4초 내 키캡 완전 퇴장 확인
            var undoBtn = GameObject.Find("UndoButton").GetComponent<Button>();
            undoBtn.onClick.Invoke();
            yield return null;
            Assert.IsFalse(pulseObj.GetComponent<Image>().enabled, "Undo 실행 직후 버튼 반짝임은 즉시 꺼져야 합니다.");

            yield return WaitSeconds(0.5f);
            Assert.IsFalse(undoGuide.IsShowing, "Undo 실행 후 Z 키캡 퇴장이 완료되어야 합니다.");
            Assert.IsFalse(keyObj.activeSelf);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
        }

        yield return new ExitPlayMode();
    }

    /// <summary>SPACE 없이 직접 원래 면으로 회전 복귀해도 1초 후 Undo 안내가 뜨고, 조기 Undo 시 생략되는지 검증합니다.</summary>
    [UnityTest]
    public IEnumerator DirectReturn_TriggersUndoGuide_AndEarlyUndoSkipsIt()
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
            var preview = Object.FindFirstObjectByType<CubePreviewController>();
            var undoGuide = map.GetComponent<TutorialUndoGuide>();

            // A. SPACE 없이 직접 원래 면으로 회전 복귀 시에도 Undo 안내 표시 확인
            Assert.IsTrue(map.TryBeginStep(Vector2.right, 3f, out float dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;

            preview.RotateRight();
            yield return WaitSeconds(0.55f);
            float rotateWait = Time.realtimeSinceStartup + 2f;
            while (preview.IsRotating && Time.realtimeSinceStartup < rotateWait) yield return null;
            preview.RotateLeft(); // SPACE 없이 직접 원래 면으로 복귀
            rotateWait = Time.realtimeSinceStartup + 3f;
            while (preview.IsPreviewing && Time.realtimeSinceStartup < rotateWait) yield return null;
            Assert.IsFalse(preview.IsPreviewing);

            yield return WaitSeconds(1.25f);
            Assert.IsTrue(undoGuide.IsShowing, "직접 원래 면으로 회전 복귀한 뒤에도 1초 후 Undo 안내가 표시되어야 합니다.");

            // B. 재시작 후 복귀 전 조기 Undo 실행 시 Undo 안내 생략 확인
            map.RestartStage();
            yield return null;
            Assert.IsFalse(undoGuide.IsShowing, "재시작 시 기존 Undo 안내가 초기화되어야 합니다.");

            Assert.IsTrue(map.TryBeginStep(Vector2.right, 3f, out dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;

            // 회전 전에 미리 Undo 1회 사용 후 다시 이동 -> 회전 -> 복귀
            map.UndoStep();
            yield return null;
            Assert.IsTrue(map.TryBeginStep(Vector2.right, 3f, out dur));
            map.AnimateStep(dur, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            map.FinishStep();
            yield return null;

            preview.RotateRight();
            yield return WaitSeconds(0.55f);
            preview.RestorePreview();
            yield return WaitSeconds(1.8f);
            Assert.IsFalse(undoGuide.IsShowing, "이미 뒤로가기를 1회 이상 사용한 경우 Undo 안내를 생략해야 합니다.");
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
