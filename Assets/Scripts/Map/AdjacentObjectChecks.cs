#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>실제 테스트 맵에서 방향 마커 알림 순서와 스냅샷의 수명을 확인합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    /// <summary>플레이 중 테스트 배치를 초기화하고 방향 마커 이벤트 갱신을 확인합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/인접면 이벤트 검증 (배치 초기화)")]
    private static void CheckAdjacentMenu() => Debug.Log(VerifyAdjacentEvents());

    /// <summary>입력 가능한 테스트 맵에서 실행하며 종료 시 원래 모드의 최초 배치로 복귀합니다.</summary>
    /// <returns>모든 검사를 통과하면 검증 항목을 반환합니다.</returns>
    public static string VerifyAdjacentEvents()
    {
        var map = FindTestMap();
        if (!Application.isPlaying || !map || !map._manager || !map._preview || !map.CanAcceptStep)
            throw new InvalidOperationException("TestScene_JW를 실행하고 맵 배치 단계에서 검증하세요.");

        var mode = map._testMode;
        int example = map._example, npc = map._npcExample;
        try
        {
            map.CheckAdjacentEvents();
            return "마커 구독, 미리보기 복귀, 행동 확정, NPC 회전 및 관찰 이벤트 검증 완료";
        }
        finally
        {
            map.AdjacentObjects.Attach(map);
            map._testMode = mode;
            map._example = example;
            map._npcExample = npc;
            map.RestartStage();
        }
    }

    /// <summary>표시 무효화와 재탐색 횟수를 따로 세어 중간 화면 및 중복 알림을 검출합니다.</summary>
    private void CheckAdjacentEvents()
    {
        var observer = AdjacentObjects;
        int scans = 0, hides = 0;
        void Count()
        {
            if (!observer.HasSnapshot) hides++;
            else scans++;
        }
        void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException($"마커 {step} 실패 (탐색 {scans}, 숨김 {hides})");
        }

        observer.Changed += Count;
        try
        {
            ShowExample(31);
            Check(observer.HasSnapshot && scans == 1, "초기화");
            observer.Attach(this);
            Check(!TryBeginStep(Vector2.right, 4f, out _) && scans == 1, "실패 입력 제외");
            observer.Detach();
            ShowExample(29);
            Check(scans == 1 && hides == 1, "구독 해제");
            observer.Attach(this);
            Check(scans == 2, "재구독 동기화");
            Check(TryBeginStep(Vector2.right, 4f, out _) && scans == 2, "연쇄 계산 중 대기");
            FinishStep(animate: false);
            Check(scans == 3, "연쇄 한 번 확정");
            UndoStep();
            Check(scans == 4, "행동 취소");

            _preview.RotateUp();
            Check(!observer.HasSnapshot, "회전 시작");
            _preview.TickPreview(_transition.Duration);
            Check(scans == 5 && _displayFace == FaceType.Top && CurrentFace == FaceType.Front, "미리보기 면");
            _preview.RotateLeft();
            _preview.RestorePreview();
            for (int i = 0; i < 3; i++) _preview.TickPreview(_transition.Duration);
            Check(scans == 6 && hides == 3 && _displayFace == CurrentFace, "연속 복귀");
            _preview.RotateDown();
            RestartStage();
            Check(scans == 7 && hides == 4, "회전 중 초기화");

            ShowNpcExample(11);
            Check(StartNpc(), "NPC 출발");
            scans = hides = 0;
            TickNpc((_npcSeconds + _transition.Duration) * 0.5f);
            Check(hides == 1 && scans == 0, "NPC 회전");
            RequestPause();
            Check(scans == 1 && _displayFace == CubeBoard.FaceOf(_observerIndex), "관찰 진입");
            RequestResume();
            Check(hides == 2 && scans == 1, "회전 재개");
            TickNpc(_npcSeconds + _transition.Duration);
            Check(scans == 2 && _displayFace == CurrentFace, "NPC 도착 시 보드와 화면 중복 제거");
        }
        finally
        {
            observer.Changed -= Count;
        }
    }

    #endregion
}
#endif
