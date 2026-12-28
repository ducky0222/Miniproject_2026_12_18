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

        CheckViewAndOpacitySync(Check);
    }

    /// <summary>반투명 전환 시점, 회전 중 Undo 차단, NPC·관찰 수동 회전 및 Space 복귀를 검증합니다.</summary>
    /// <param name="check">실패 시 단계와 사유를 예외로 보고하는 검사 함수입니다.</param>
    private void CheckViewAndOpacitySync(Action<bool, string> check)
    {
        // 1. 회전 중 Undo 차단 및 정지 확인 중 Undo 허용
        ShowExample(29);
        check(TryBeginStep(Vector2.right, 4f, out _), "회전 Undo 준비 이동");
        FinishStep();
        check(CanUndo && _preview != null, "이동 직후 Undo 가능");
        _preview.RotateUp();
        check(_preview.IsRotating && !CanUndo, "화면 회전 중 Undo 차단");
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsRotating && _preview.IsPreviewing && CanUndo, "정지 미리보기 중 Undo 허용");
        UndoStep();
        check(!_preview.IsPreviewing && !CanUndo && _displayFace == FaceType.Front, "미리보기 중 Undo 복구");

        // 2. 반투명 전환 시점(NPC 시작 일반 -> 관찰 반투명 -> 재개 반투명 유지 -> 복구 일반) 및 관찰 수동 회전·Space
        ShowNpcExample(0);
        check(StartNpc(), "투명도 검증 NPC 시작");
        check(Mathf.Approximately(_observer.color.a, _playerColor.a), "NPC 시작 직후 플레이어 일반 외형 유지");
        RequestPause();
        check(Mathf.Approximately(_observer.color.a, _playerColor.a * _observerAlpha), "관찰 진입 시 플레이어 반투명 전환");
        _preview.RotateUp();
        check(_preview.IsRotating, "관찰 모드 수동 회전 시작");
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && _displayFace == FaceType.Top, "관찰 모드 수동 회전 완료");
        _preview.RestorePreview();
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsPreviewing && _displayFace == FaceType.Front, "관찰 모드 Space 플레이어 면 복귀");
        _preview.RotateRight();
        _preview.TickPreview(_transition.Duration);
        RequestResume();
        check(_manager.CurrentState == GameState.NpcRunning && !_preview.IsPreviewing &&
            _displayFace == FaceType.Front &&
            Mathf.Approximately(_observer.color.a, _playerColor.a * _observerAlpha), "관찰 종료 후 반투명 유지 및 NPC 면 복귀");
        RestoreRun();
        check(Mathf.Approximately(_observer.color.a, _playerColor.a), "재시작 후 플레이어 일반 외형 복원");

        // 3. NPC 이동 중 수동 회전, 화면 밖 이동 지속, Space 플레이어 면 전환 및 표시 면 진입 시 자동 추적 재개
        ShowNpcExample(0);
        check(StartNpc(), "NPC 수동 확인 시작");
        _preview.RotateUp();
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && _displayFace == FaceType.Top, "NPC 이동 중 수동 회전");
        TickNpc(_npcSeconds + 0.01f);
        check(_run.Position == 12 && _preview.IsPreviewing && _displayFace == FaceType.Top, "화면 밖 NPC 이동 지속");
        _preview.RestorePreview();
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsPreviewing && _displayFace == FaceType.Front, "NPC 면과 일치하는 Space 복귀 시 자동 추적 재개");
        RestoreRun();

        // 플레이어가 앞면, NPC가 윗면일 때 Space는 플레이어 면으로 전환하고 이미 표시 중이면 무동작
        ShowNpcExample(11);
        check(StartNpc() && CurrentFace == FaceType.Top, "타면 NPC 시작");
        _preview.RestorePreview();
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && _displayFace == FaceType.Front, "NPC 이동 중 Space 플레이어 면 전환");
        _preview.RestorePreview();
        check(!_preview.IsRotating && _displayFace == FaceType.Front, "이미 플레이어 면일 때 Space 중복 전환 차단");
        RestoreRun();

        // NPC가 수동 확인 중인 인접면으로 진입하면 자동 추적 재개
        var crossBoard = new InteractionBoard { Player = 6 };
        crossBoard.Cells[StageData.GetIndex(FaceType.Front, 4, 2)] = InteractionPiece.Npc;
        crossBoard.Goals[StageData.GetIndex(FaceType.Right, 2, 2)] = true;
        ShowBoard(crossBoard, CubeEdge.East);
        check(StartNpc() && CurrentFace == FaceType.Front, "인접면 진입 추적 준비");
        _preview.RotateRight();
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && _displayFace == FaceType.Right && CurrentFace == FaceType.Front, "우측 면 선행 확인");
        TickNpc(_npcSeconds + _transition.Duration + 0.01f);
        check(CurrentFace == FaceType.Right && !_preview.IsPreviewing && _displayFace == FaceType.Right &&
            _actor.GetComponent<SpriteRenderer>().enabled, "NPC 표시 면 진입 시 자동 추적 재개");
        RestoreRun();

        // 4. 수동 회전으로 플레이어 면 복귀 시 Space 없이 즉시 재개 (단순 왕복 및 90도 회전 복귀)
        ShowNpcExample(0);
        _preview.RotateUp();
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && !CanAcceptStep && _displayFace == FaceType.Top, "수동 회전 중 이동 차단");
        _preview.RotateDown();
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsPreviewing && CanAcceptStep && CanStartNpc && _displayFace == FaceType.Front,
            "단순 왕복 복귀 시 Space 없이 배치 재개");

        // 위 -> 오른쪽 -> 아래로 3회 회전하면 90도 돌아간 앞면(플레이어 면)에 도착합니다.
        _preview.RotateUp();
        _preview.TickPreview(_transition.Duration);
        _preview.RotateRight();
        _preview.TickPreview(_transition.Duration);
        _preview.RotateDown();
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsPreviewing && CanAcceptStep && _displayFace == FaceType.Front &&
            PlayOrientation.QuarterTurns != 0, "90도 회전 복귀 시 현재 방향 채택 및 배치 재개");
        check(TryBeginStep(Vector2.up, 4f, out _), "채택한 방향 기준 즉시 이동 가능");
        FinishStep();

        // 관찰 모드에서도 단순 왕복으로 플레이어 면에 돌아오면 Space 없이 관찰 재개
        ShowNpcExample(0);
        check(StartNpc(), "관찰 왕복 복귀용 NPC 시작");
        RequestPause();
        _preview.RotateUp();
        _preview.TickPreview(_transition.Duration);
        check(_preview.IsPreviewing && _displayFace == FaceType.Top, "관찰 중 윗면 확인");
        _preview.RotateDown();
        _preview.TickPreview(_transition.Duration);
        check(!_preview.IsPreviewing && _displayFace == FaceType.Front, "관찰 모드 단순 왕복 시 Space 없이 재개");
        RestoreRun();
    }

    #endregion
}
#endif
