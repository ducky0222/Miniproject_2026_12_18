#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>플레이 모드의 테스트 맵에서 실제 진행 상태와 보드의 동기화를 검사합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    /// <summary>테스트 맵의 현재 배치를 초기화하고 검증을 마친 뒤 원래 모드로 돌아갑니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/게임 상태 연동 검증 (배치 초기화)")]
    private static void CheckGameStateMenu() => Debug.Log(VerifyGameState());

    /// <summary>배치 정지, 모서리 관찰, 재시작, 초기화, 성공과 실패 복구를 순서대로 실행합니다.</summary>
    /// <returns>모든 검사를 통과한 경우 완료 메시지입니다.</returns>
    public static string VerifyGameState()
    {
        var map = FindTestMap();
        if (!Application.isPlaying || !map || !map._manager || !map.CanAcceptStep)
            throw new InvalidOperationException("매니저가 연결된 테스트 씬의 맵 배치 단계에서 실행하세요.");

        var mode = map._testMode;
        int page = map._npcExample;
        int example = map._example;
        try
        {
            map.CheckSession();
            return "상태 연동 검증 완료 · 배치 정지, 관찰, 복구, 초기화, 성공, 실패";
        }
        finally
        {
            map._npcExample = page;
            map._example = example;
            map._testMode = mode;
            map.RestartStage();
        }
    }

    /// <summary>프레임 시간 대신 지정한 시간만큼 진행시켜 경계와 정지 시점의 상태를 비교합니다.</summary>
    private void CheckSession()
    {
        void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException($"상태 연동 실패 · {label} · {_manager.CurrentState}");
        }

        ShowNpcExample(0);
        RequestPause();
        Check(_manager.CurrentState == GameState.PlacementPaused &&
            !TryBeginStep(Vector2.up, 4f, out _) && !StartNpc(), "배치 입력 차단");
        RequestResume();
        Check(CanAcceptStep, "배치 재개");

        ShowNpcExample(11);
        Check(StartNpc() && !StartNpc() && !TryBeginStep(Vector2.right, 4f, out _), "출발과 중복 제한");
        TickNpc((_npcSeconds + _transition.Duration) * 0.5f);
        var run = _run;
        var position = _actor.transform.position;
        float elapsed = _npcTime;
        RequestPause();
        TickNpc(1f);
        Check(_manager.CurrentState == GameState.Observing && _npcTime == elapsed &&
            _run == run && !TryBeginStep(Vector2.up, 4f, out _), "관찰 중 정지");
        RequestResume();
        Check(_manager.CurrentState == GameState.NpcRunning && _actor.transform.position == position,
            "면 회전 복원");
        TickNpc(2f);
        Check(_manager.CurrentState == GameState.Cleared && !CanRestoreRun && !CanAcceptStep, "성공 잠금");
        RestartStage();
        Check(CanAcceptStep && _run == null, "다시하기");

        ShowNpcExample(14);
        int initial = _interaction.Player;
        Check(TryBeginStep(Vector2.right, 4f, out _), "배치 변경");
        RequestPause();
        FinishStep();
        Check(_interaction.Player == initial && _pending != null, "이동 중 정지");
        RequestResume();
        FinishStep();
        int moved = _interaction.Player;
        Check(moved != initial && StartNpc(), "변경 배치 실행");
        RequestPause();
        RestoreRun();
        Check(CanAcceptStep && _interaction.Player == moved && CanUndo, "실행 직전 복구와 기록 보존");
        Check(StartNpc(), "재출발");
        RequestPause();
        RestartStage();
        Check(CanAcceptStep && _interaction.Player == initial && _run == null && !CanUndo, "최초 상태 초기화");

        ShowExample(29);
        var original = _interaction;
        Check(TryBeginStep(Vector2.right, 4f, out _), "연쇄 반응 준비");
        FinishStep();
        Check(CanUndo && _interaction != original, "연쇄 반응 기록");
        UndoStep();
        Check(!CanUndo && _interaction == original && _interaction.Cells[12] == InteractionPiece.Water,
            "연쇄 반응 한 번에 취소");
        ShowExample(31);
        Check(!TryBeginStep(Vector2.right, 4f, out _) && !CanUndo, "실패한 이동 기록 제외");

        ShowNpcExample(3);
        Check(StartNpc() && _manager.CurrentState == GameState.Failure, "고립 즉시 실패");
        RequestPause();
        RestoreRun();
        Check(_manager.CurrentState == GameState.Failure, "실패 연출 보호");
        for (int i = 0; i < 100 && _run != null; i++)
        {
            _actor.GetComponent<Animator>().Update(0.1f);
            TickNpc(0.1f);
        }
        Check(CanAcceptStep && _run == null && _manager.PreviousState == GameState.Failure, "사망 후 자동 복구");
    }

    #endregion
}
#endif
