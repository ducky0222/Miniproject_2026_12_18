#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>실제 풀과 플레이어가 있는 테스트 맵에서 웨이브 연출을 검증합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    [UnityEditor.MenuItem("Tools/Test JW/상호작용 웨이브 검증 (배치 초기화)")]
    private static void CheckInteractionMenu() => Debug.Log(VerifyInteractionVisuals());

    /// <summary>기본 연출 시간으로 02 튜토리얼의 연쇄 배치와 중단 경로를 검사합니다.</summary>
    /// <returns>검사한 항목의 요약입니다.</returns>
    public static string VerifyInteractionVisuals()
    {
        var map = FindTestMap();
        if (!Application.isPlaying || !map || !map._manager || !map.CanAcceptStep)
            throw new InvalidOperationException("TestScene_JW에서 배치 단계에 실행하세요.");
        var saved = map._visualPlayer;
        map._visualPlayer = new InteractionVisualPlayer();
        try
        {
            map.CheckInteractionVisuals();
            return "웨이브 순서, 동시 생성, 입력 제한, 복구, 일시정지, 넉백 검증 완료";
        }
        finally
        {
            if (map._manager.Can(GameAction.Resume)) map.RequestResume();
            map.CancelInteraction();
            map._visualPlayer = saved;
            map.RestartStage();
        }
    }

    /// <summary>실제 게임의 걸음 완료 경로로 시작하고 단계별로 시간을 전진시킵니다.</summary>
    private void CheckInteractionVisuals()
    {
        var board = new InteractionBoard { Player = 10 };
        board.Cells[11] = board.Cells[7] = InteractionPiece.Tree;
        board.Mobile[11] = true;
        board.Cells[12] = InteractionPiece.Pit;
        board.Cells[13] = InteractionPiece.Grass;
        board.Cells[0] = InteractionPiece.Npc;
        board.Goals[4] = true;
        var waves = new List<int>();
        int starts = 0, ends = 0;
        void Begin() => starts++;
        void End() => ends++;
        void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("웨이브 검사 실패 · " + label);
        }
        void Step()
        {
            Require(TryBeginStep(Vector2.right, 4, out var seconds), "걸음 시작");
            AnimateStep(seconds, AnimationCurve.Linear(0, 0, 1, 1));
            FinishStep();
        }
        InteractionWaveStarted += waves.Add;
        InteractionStarted += Begin;
        InteractionCompleted += End;
        try
        {
            ShowBoard(board, CubeEdge.East);
            Require(CanStartNpc, "NPC 시작 전제");
            Step();
            Require(IsInteractionPlaying && CanUndo && !CanStartNpc && !StartNpc() &&
                !TryBeginStep(Vector2.up, 4, out _), "재생 중 입력");
            Require(_interaction.Cells[7] == InteractionPiece.Pit &&
                _objects[7].Definition == DefinitionFor(InteractionPiece.Tree, false), "판정과 표시 분리");
            _visualPlayer.Tick(this, 0.30f);
            Require(_objects[7].GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Burn"), "연쇄 연소");
            _visualPlayer.Tick(this, 0.10f);
            Require(_objects[17] && _objects[11] && !_objects[2], "동시 생성");
            _visualPlayer.Tick(this, 1f);
            Require(starts == 1 && ends == 1 && waves.Count == 3 && waves[0] == 0 && waves[1] == 1 &&
                waves[2] == 2 && _objects[2] && CanStartNpc, "단계 순서와 잠금 해제");
            UndoStep();
            Require(_interaction == board && !CanUndo, "한 번에 복구");
            Step();
            _visualPlayer.Tick(this, 0.31f);
            UndoStep();
            Require(!IsInteractionPlaying && _interaction == board && ends == 1, "재생 중 취소");
            Step();
            RequestPause();
            Require(!IsInteractionPlaying && _objects[2] && ends == 2, "일시정지 스킵");
            RequestResume();
            UndoStep();
            Step();
            RestartStage();
            Require(!IsInteractionPlaying && ends == 2, "초기화");
            ShowBoard(InteractionExamples.Create(3), CubeEdge.East);
            Step();
            Require(IsInteractionPlaying && _interaction.HasKnockback, "넉백 연출");
            CompleteInteraction();
            Require(_objects[12] && CanAcceptStep, "넉백 결과");
        }
        finally
        {
            InteractionWaveStarted -= waves.Add;
            InteractionStarted -= Begin;
            InteractionCompleted -= End;
        }
    }

    #endregion
}
#endif
