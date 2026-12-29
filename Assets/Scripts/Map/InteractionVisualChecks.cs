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
            map.CheckPushEffects();
            map.CheckReactionStages();
            return "웨이브, 복구, 일시정지, 넉백, 이동 먼지 8종과 다중 밀기, 반응 29종 검증 완료";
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
                _objects[7].Definition == DefinitionFor(InteractionPiece.Tree), "판정과 표시 분리");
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
            UndoStep();
            Require(!IsInteractionPlaying && _interaction.Cells[12] == InteractionPiece.Water, "성장 전 복구");
            Step();
            _visualPlayer.Tick(this, 0.35f);
            UndoStep();
            Require(!IsInteractionPlaying && _interaction.Cells[12] == InteractionPiece.Water &&
                _player.transform.position == _faces[(int)CurrentFace].TransformPoint(LocalPosition(11)), "넉백 도중 복구");
            Step();
            _visualPlayer.Tick(this, 0.35f);
            RequestPause();
            Require(!IsInteractionPlaying && _player.transform.position ==
                _faces[(int)CurrentFace].TransformPoint(LocalPosition(11)), "넉백 일시정지 스킵");
            RequestResume();
            Require(_objects[12] && CanAcceptStep, "넉백 결과");
            UndoStep();
            Step();
            _visualPlayer.Tick(this, 0.35f);
            RestartStage();
            Require(!IsInteractionPlaying && !_knockbackStarted, "넉백 도중 초기화");
        }
        finally
        {
            InteractionWaveStarted -= waves.Add;
            InteractionStarted -= Begin;
            InteractionCompleted -= End;
        }
    }

    /// <summary>실제 밀기에만 먼지가 나타나고 이동 확정 및 배치 초기화 시 사라지는지 확인합니다.</summary>
    private void CheckPushEffects()
    {
        var curve = AnimationCurve.Linear(0, 0, 1, 1);
        var pieces = new[] { InteractionPiece.Fire, InteractionPiece.Water, InteractionPiece.Dirt,
            InteractionPiece.Grass, InteractionPiece.Wind, InteractionPiece.Ice, InteractionPiece.Tree, InteractionPiece.Rock };
        foreach (var piece in pieces)
        {
            var board = new InteractionBoard { Player = 11 };
            board.Cells[12] = piece;
            if (InteractionBoard.IsObstacle(piece))
            {
                ShowBoard(board, CubeEdge.East);
                if (TryBeginStep(Vector2.right, 4f, out _) || _objects[12].transform.Find("MoveEffect").gameObject.activeSelf)
                    throw new InvalidOperationException($"고정 장애물 밀기 오류 · {piece}");
                board.Mobile[12] = true;
            }
            else board.Cells[13] = InteractionPiece.Wind;
            ShowBoard(board, CubeEdge.East);
            if (!TryBeginStep(Vector2.right, 4f, out var seconds))
                throw new InvalidOperationException($"먼지 검사 이동 실패 · {piece}");
            var first = _objects[12].transform.Find("MoveEffect");
            if (first.gameObject.activeSelf) throw new InvalidOperationException("이동 전 먼지 잔상");
            AnimateStep(seconds * 0.5f, curve);
            foreach (var index in _pending.Pushed)
            {
                var item = _objects[index];
                var dust = item.transform.Find("MoveEffect");
                var animator = dust.GetComponent<Animator>();
                var renderer = dust.GetComponent<SpriteRenderer>();
                var center = dust.localPosition.y - dust.localScale.y * (80f / 256f);
                bool obstacle = InteractionBoard.IsObstacle(board.Cells[index]);
                int expectedOrder = item.Renderer.sortingOrder + (obstacle ? 1 : -1);
                if (!dust.gameObject.activeInHierarchy || !renderer.enabled || !renderer.sprite ||
                    !animator.GetCurrentAnimatorStateInfo(0).IsName("BaseDust") ||
                    !Mathf.Approximately(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.5f) ||
                    !Mathf.Approximately(center, item.GetComponent<ObjectShadow>().Offset.y) ||
                    !Mathf.Approximately(dust.localScale.x, obstacle ? 1.2f : 0.6f) ||
                    renderer.sortingOrder != expectedOrder ||
                    renderer.sortingOrder >= _player.GetComponent<SpriteRenderer>().sortingOrder)
                    throw new InvalidOperationException($"이동 먼지 표시 오류 · {piece} · {index}");
            }
            // 마지막 보간 프레임이 생략되는 경우도 검사합니다.
            FinishStep();
            if (first.gameObject.activeSelf) throw new InvalidOperationException($"밀기 종료 후 먼지 잔상 · {piece}");
        }
    }

    /// <summary>실제 풀을 사용해 중간 단계에서도 판정 데이터가 바뀌지 않는지 확인합니다.</summary>
    private void CheckReactionStages()
    {
        void Step()
        {
            if (!TryBeginStep(Vector2.right, 4f, out var seconds))
                throw new InvalidOperationException("반응 검사 중 이동 실패");
            AnimateStep(seconds, AnimationCurve.Linear(0, 0, 1, 1));
            FinishStep();
        }

        void Expect(int tile, InteractionPiece piece, string state)
        {
            var item = _objects[tile];
            if (!item || item.Definition != DefinitionFor(piece) ||
                !item.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName(state))
                throw new InvalidOperationException($"표시 불일치 · {tile} {piece} {state}");
        }

        for (int n = 0; n < 29; n++)
        {
            ShowBoard(InteractionExamples.Create(n), CubeEdge.East);
            if (n >= 17)
            {
                Step();
                CompleteInteraction();
            }
            var pushed = _objects[12];
            Step();
            var expected = InteractionExamples.Cases[n].Expected;
            _visualPlayer.Tick(this, 0.13f);
            if (n is 18 or 19 or 26 or 27 or 28)
            {
                var visual = pushed.Visual;
                var origin = LocalPosition(13);
                var down = visual.transform.localRotation * Vector3.down;
                var scale = visual.transform.localScale;
                var color = pushed.Renderer.color;
                bool sinkingRock = n is 26 or 27;
                void CheckDepth(float progress, float depth)
                {
                    visual.SampleRockSink(progress);
                    var target = origin + down * (sinkingRock ? depth : 0f);
                    if (Vector3.Distance(visual.transform.localPosition, target) > 0.005f ||
                        visual.transform.localScale != scale || pushed.Renderer.color != color)
                        throw new InvalidOperationException($"침강 위치 또는 외형 오류 · {n} · {progress}");
                }
                CheckDepth(0f, 0f);
                CheckDepth(0.5f, 0.066f);
                CheckDepth(0.83f, 0.156f);
                CheckDepth(0.75f, 0.125f);
            }
            if (_interaction.Cells[13] != expected)
                throw new InvalidOperationException($"임시 그림이 보드를 변경했습니다 · {n}");
            if (n is 11 or 17 or 21 or 25)
                Expect(13, InteractionPiece.Hole, "Fade");
            else if (_objects[13] && _objects[13].Definition == DefinitionFor(InteractionPiece.Hole) &&
                _objects[13].GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Fade"))
                throw new InvalidOperationException($"직접 낙하가 아닌 구멍 소멸 · {n}");
            _visualPlayer.Tick(this, 0.07f);
            if (n == 0) Expect(13, InteractionPiece.Ice, "Melt");
            if (n == 4) Expect(13, InteractionPiece.Tree, "Condense");
            if (n is 1 or 9 or 10) Expect(13, expected, "Fill");
            if (expected == InteractionPiece.Dirt)
            {
                Expect(13, expected, "Spawn");
                var clips = _objects[13].GetComponent<Animator>().GetCurrentAnimatorClipInfo(0);
                if (clips.Length != 1 || clips[0].clip.name != "Earth_Spawn" || clips[0].clip.isLooping)
                    throw new InvalidOperationException("흙 생성 클립 또는 반복 설정 오류");
            }
            if (n == 14)
            {
                if (_objects[13].transform.localScale != Vector3.zero)
                    throw new InvalidOperationException($"기본 이미지 등장 연출 누락 · {n}");
            }
            _visualPlayer.Tick(this, 1f);
            if (n is 26 or 27 && pushed && pushed.transform.localPosition != LocalPosition(13))
                throw new InvalidOperationException($"침강 후 위치 복구 실패 · {n}");
            if (n is 0 or 4 or 12 or 20 or 22 or 24) Expect(13, expected, "Idle");
            if (IsInteractionPlaying) throw new InvalidOperationException($"연출 종료 실패 · {n}");
            for (int i = 0; i < _objects.Length; i++)
            {
                var item = _objects[i];
                var definition = DefinitionFor(_interaction.Cells[i]);
                if (definition ? !item || item.Definition != definition ||
                    item.transform.localScale != definition.Prefab.transform.localScale : item)
                    throw new InvalidOperationException($"최종 표시 불일치 · {n} {i}");
                var goal = _goals[i];
                if (_interaction.Goals[i] ? !goal || goal.Definition.ObjectType != MapObjectType.Goal : goal)
                    throw new InvalidOperationException($"최종 목표 표시 불일치 · {n} {i}");
            }
        }

        ShowBoard(InteractionExamples.Create(1), CubeEdge.East);
        Step();
        _visualPlayer.Tick(this, 0.11f);
        UndoStep();
        Expect(13, InteractionPiece.Tree, "DefaultPose");
        Expect(12, InteractionPiece.Fire, "Idle");
    }

    #endregion
}
#endif
