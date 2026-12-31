using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>01.Tutorial의 흙 생성 -> 1차 NPC 시작 -> ||+ESC -> 팝업 재시작 -> 풀 생성 -> 2차 강화 NPC 시작 4단계를 검증합니다.</summary>
public sealed class TutorialClearGuideTests
{
    #region PlayMode Tests

    /// <summary>클리어 유도 4단계 전 과정이 순서대로 표시되고 전환되는지 검증합니다.</summary>
    [UnityTest]
    public IEnumerator ClearGuide_ProgressesThroughAllFourStagesAndEnhancedFinalStart()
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
            var moveGuide = map.GetComponent<TutorialMoveGuide>();
            var clearGuide = map.GetComponent<TutorialClearGuide>();
            Assert.IsNotNull(clearGuide, "PlayableCubemap에 TutorialClearGuide가 부착되어야 합니다.");

            // 테스트 시간 단축을 위해 NPC 일시정지 안내 대기만 0.3초로 임시 설정
            var mso = new SerializedObject(moveGuide);
            mso.FindProperty("_npcPauseGuideDelay").floatValue = 0.3f;
            mso.ApplyModifiedPropertiesWithoutUndo();

            // 1. 보드에 흙(Dirt) 생성 시뮬레이션(물+불구덩이 상호작용 결과) -> 1차 일반 NPC 시작 반짝임
            SetBoardCell(map, StageData.GetIndex(FaceType.Right, 3, 2), InteractionPiece.Empty);
            SetBoardCell(map, StageData.GetIndex(FaceType.Right, 4, 2), InteractionPiece.Dirt);
            yield return null;
            Assert.IsTrue(clearGuide.IsStartNpcShowing, "흙 생성 후 1차 NPC 시작 버튼 반짝임이 표시되어야 합니다.");
            Assert.IsFalse(clearGuide.IsEnhancedStartNpcShowing, "1차 단계에서는 강화 이중 글로우가 꺼져 있어야 합니다.");

            // 2. NPC 시작 -> 0.35초 후 우상단 일시정지 || + ESC 키캡 표시 확인
            Assert.IsTrue(map.StartNpc());
            yield return null;
            Assert.IsFalse(clearGuide.IsStartNpcShowing, "NPC 출발 직후 NPC 시작 반짝임은 꺼져야 합니다.");

            yield return WaitSeconds(0.45f);
            Assert.IsTrue(clearGuide.IsPauseEscShowing, "대기 경과 후 일시정지 || 버튼 반짝임과 ESC 키캡이 표시되어야 합니다.");
            var escObj = GameObject.Find("TutorialPauseKeyEsc");
            Assert.IsNotNull(escObj);
            Assert.IsTrue(escObj.activeSelf);

            // 3. 일시정지 팝업 열기 -> ESC 퇴장 + 팝업 내 재시작 버튼 반짝임 확인
            map.TogglePause();
            yield return null;
            Assert.AreEqual(GameState.Observing, map.Manager.CurrentState);
            Assert.IsTrue(clearGuide.IsPopupRestartShowing, "일시정지 팝업에서 재시작 버튼 반짝임이 표시되어야 합니다.");

            yield return WaitSeconds(0.45f);
            Assert.IsFalse(clearGuide.IsPauseEscShowing, "일시정지 진입 후 ESC 키캡이 완전히 퇴장해야 합니다.");

            // 4. 재시작 실행 -> 직전 배치 복구 및 강조 종료 확인
            map.RestoreRun();
            yield return null;
            Assert.AreEqual(GameState.Placement, map.Manager.CurrentState);
            Assert.IsFalse(clearGuide.IsPopupRestartShowing);
            Assert.IsFalse(clearGuide.IsStartNpcShowing);

            // 5. 보드에 풀(Grass) 생성(흙+나무 상호작용 결과) -> 2차 강화 NPC 시작 반짝임(이중 글로우) 확인
            SetBoardCell(map, StageData.GetIndex(FaceType.Right, 4, 2), InteractionPiece.Empty);
            SetBoardCell(map, StageData.GetIndex(FaceType.Back, 3, 2), InteractionPiece.Grass);
            yield return null;
            Assert.IsTrue(clearGuide.IsStartNpcShowing, "풀 생성 후 2차 강화 NPC 시작 반짝임이 표시되어야 합니다.");
            Assert.IsTrue(clearGuide.IsEnhancedStartNpcShowing, "2차 단계에서는 강화 이중 글로우가 켜져야 합니다.");

            // 6. 최종 NPC 시작 클릭 시 안내 완전 종료 확인
            Assert.IsTrue(map.StartNpc());
            yield return null;
            Assert.IsFalse(clearGuide.IsStartNpcShowing);
            Assert.IsFalse(clearGuide.IsEnhancedStartNpcShowing);
        }
        finally
        {
            Application.runInBackground = prevRunInBackground;
        }

        yield return new ExitPlayMode();
    }

    #endregion

    #region Private Methods

    private static void SetBoardCell(PlayableCubemap map, int index, InteractionPiece piece)
    {
        var field = typeof(PlayableCubemap).GetField("_interaction", BindingFlags.Instance | BindingFlags.NonPublic);
        var board = (InteractionBoard)field.GetValue(map);
        board.Cells[index] = piece;
    }

    private static IEnumerator WaitSeconds(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end)
            yield return null;
    }

    #endregion
}
