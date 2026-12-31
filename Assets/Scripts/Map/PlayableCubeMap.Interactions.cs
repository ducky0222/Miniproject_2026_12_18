using UnityEngine;
using static InteractionPiece;

/// <summary>공통 보드의 배치, 밀기 연출과 확정된 보드의 화면 반영을 담당합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // 현재 이동과 NPC 실행에서 공유하는 확정 보드입니다.
    private InteractionBoard _interaction;
    // 걸음이 끝나면 적용할 다음 보드입니다. 적용하거나 이동을 취소하면 비웁니다.
    private InteractionBoard _pending;

    #endregion

    #region Private Methods

    /// <summary>이전 걸음을 취소하고 새 배치의 시작 면을 표시합니다.</summary>
    /// <param name="state">화면에 반영할 독립적인 보드입니다.</param>
    /// <param name="heading">배치에서 지정한 NPC 최초 방향입니다.</param>
    /// <param name="restoring">실행 전 화면 복구까지 마친 뒤 호출자가 전환을 확정할 경우 참입니다.</param>
    /// <param name="playNpcRestart">최초 입장 시 NPC 등장 애니메이션을 재생할지 여부입니다.</param>
    private void ShowBoard(InteractionBoard state, CubeEdge heading, bool restoring = false, bool playNpcRestart = false)
    {
        ReleasePause();
        ResetPlacement();
        InitialHeading = heading;
        CurrentFace = CubeBoard.FaceOf(state.Player);
        _faces[(int)CurrentFace].gameObject.SetActive(true);
        ApplyInteraction(state, playNpcRestart: !restoring && playNpcRestart);
        if (!restoring)
        {
            _history.Clear();
            if (_manager) _manager.TryTransition(BoardLoadAction);
            CommitBoard();
            BoardLoaded?.Invoke();
        }
    }

    /// <summary>일반 맵과 테스트 맵의 재배치 전에 이동과 면 회전을 취소합니다.</summary>
    private void ResetPlacement()
    {
        CancelInteraction();
        if (_preview) _preview.CancelPreview(publish: false);
        EndRun();
        _player.CancelMapStep();
        if (_trapFeedback) _trapFeedback.SuppressImmediate(_player.transform.position);
        if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
        StopPushEffects();
        _interaction = _pending = null;
        _transition.ResetStage();
        _orientation = default;
        _plan = default;
        _entered = false;
        _knockbackStarted = false;
        _knockbackEntered = false;
        _knockbackDuration = 0f;
        _knockbackRotationTime = 0f;
        foreach (var face in _faces)
        {
            face.gameObject.SetActive(false);
            face.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            face.localScale = Vector3.one;
        }
    }

    /// <summary>플레이어가 진입할 면에서 물체를 함께 밀고, 그 면을 벗어나는 물체만 접습니다.</summary>
    /// <param name="progress">출발점에서 한 칸까지의 보간 비율입니다.</param>
    private void AnimatePush(float progress)
    {
        if (_pending == null || _pending.Pushed.Count == 0) return;
        var face = CubeBoard.FaceOf(_plan.Target);
        var direction = StepVector(_plan.Arrival);
        foreach (int index in _pending.Pushed)
        {
            // 다음 면부터는 보이지 않으므로 이동 확정 시 보드 배치만 갱신합니다.
            if (CubeBoard.FaceOf(index) != face) break;
            var item = _objects[index];
            float distance = progress;
            int target = CubeBoard.Advance(index, _plan.Arrival, out _);
            if (CubeBoard.FaceOf(target) != face)
            {
                distance = _transition.FoldPush(index, progress, item.Definition.Prefab.transform.localScale,
                    _offset, direction);
            }
            item.transform.localPosition = LocalPosition(index) + direction * distance;
            if (item.MoveEffect) item.MoveEffect.Sample(progress);
        }
    }

    /// <summary>배치 변경으로 원본 참조가 교체되기 전에 밀던 물체의 먼지를 숨깁니다.</summary>
    private void StopPushEffects()
    {
        if (_pending == null) return;
        foreach (int index in _pending.Pushed)
        {
            var item = _objects[index];
            if (item && item.MoveEffect) item.MoveEffect.Stop();
        }
    }

    /// <summary>상호작용 칸의 점유물을 카탈로그의 분류와 세부 번호로 변환합니다.</summary>
    /// <param name="p">현재 칸의 점유물입니다.</param>
    /// <returns>표시할 정의이며 빈칸이거나 일치하는 정의가 없으면 null입니다.</returns>
    private MapObjectDefinition DefinitionFor(InteractionPiece p)
    {
        var catalog = _objectPool.Catalog;
        if (p == Empty) return null;
        if (p == Fixed) return catalog.Find(MapObjectType.StaticWall);
        if (p == InteractionPiece.Npc) return catalog.Find(MapObjectType.Npc);
        if (InteractionBoard.IsItem(p)) return catalog.Find(MapObjectType.Item, p - Fire);
        if (InteractionBoard.IsTrap(p)) return catalog.Find(MapObjectType.Dig, p - Hole);
        return catalog.Find(MapObjectType.InteractableWall, p - Ice);
    }

    /// <summary>보드를 확정하고 면, 풀 인스턴스와 플레이어 위치를 동기화합니다.</summary>
    /// <param name="state">새로 선택한 배치 또는 이동이 완료된 보드입니다.</param>
    /// <param name="playNpcRestart">배치 반영과 함께 NPC 등장 애니메이션을 재생할지 여부입니다.</param>
    private void ApplyInteraction(InteractionBoard state, bool playNpcRestart = false, bool animate = false)
    {
        bool placing = _interaction == null;
        _interaction = state;
        FindActors(state);
        // 복구하는 과거 보드의 넉백은 재생하지 않습니다.
        int displayTile = !placing && state.HasKnockback ? state.Knockback.Start : state.Player;
        var face = CubeBoard.FaceOf(displayTile);
        if (face != CurrentFace)
        {
            _faces[(int)CurrentFace].gameObject.SetActive(false);
            CurrentFace = face;
            _faces[(int)face].gameObject.SetActive(true);
            _orientation = default;
            _faces[(int)face].localRotation = Quaternion.identity;
        }
        if (!animate || !_visualPlayer.Prepare(this, state.Events))
        {
            _visualPlayer.ClearFills();
            SyncObjectsInstant(state, placing);
        }
        // 최초 배치에서는 즉시 맞추고, 동기식 검증(animate=false)에서는 부유 오프셋을 생략합니다.
        SyncPlayerTrapFeedback(snap: placing, allowFeedback: placing || animate);
        if (IsInteractionPlaying) _player.EndMapMotion();
        if (placing || _plan.ChangesFace) RefreshNpcFacing(playRestart: playNpcRestart);
    }

    /// <summary>보드의 오브젝트 풀 인스턴스와 전환 렌더러 등록을 현재 상태에 맞게 동기화합니다.</summary>
    /// <param name="state">화면에 표시할 보드 상태입니다.</param>
    /// <param name="placing">최초 배치로 NPC 외형까지 초기화할지 여부입니다.</param>
    private void SyncObjectsInstant(InteractionBoard state, bool placing)
    {
        for (int i = 0; i < state.Cells.Length; i++)
            SyncTile(i, state.Cells[i], state.Mobile[i], placing);
    }

    /// <summary>확산 중에는 화면에 아직 나타나지 않은 발밑 함정의 효과를 보류합니다.</summary>
    /// <param name="tile">현재 플레이어를 표시하는 칸입니다.</param>
    /// <param name="piece">해당 칸에 적용하려는 점유물입니다.</param>
    /// <returns>생성 대기 중이면 이전 점유물, 그 외에는 전달된 점유물입니다.</returns>
    private InteractionPiece DisplayedPlayerPiece(int tile, InteractionPiece piece) =>
        _visualPlayer.PlayerFill is InteractionEvent fill && fill.Tile == tile ? fill.BeforePiece : piece;

    /// <summary>발밑 생성 때만 진입 효과를 허용하고 아래 칸이 완성되면 물가 반사만 갱신합니다.</summary>
    /// <param name="fill">이번 이동에서 생성 연출을 마친 발밑 함정 또는 인접 물웅덩이입니다.</param>
    private void OnFillCompleted(InteractionEvent fill)
    {
        if (_run != null || _interaction == null ||
            _interaction.Cells[fill.Tile] != fill.AfterPiece || CubeBoard.FaceOf(fill.Tile) != CurrentFace) return;
        int player = _interaction.Player;
        bool underfoot = player == fill.Tile;
        if (!underfoot && SouthTile(player, _orientation) != fill.Tile) return;
        bool visible = _player.GetComponent<SpriteRenderer>().enabled && (!_preview || !_preview.IsPreviewing);
        if (underfoot && _trapFeedback)
        {
            var ground = _faces[(int)CurrentFace].TransformPoint(LocalPosition(player));
            _trapFeedback.SetStandingState(ground, fill.AfterPiece, visible);
        }
        SyncWaterReflection(player, _orientation, visible, triggerEntry: underfoot);
    }

    /// <summary>중간 연출은 표시만 바꾸고 판정 보드는 최종 상태로 유지합니다.</summary>
    private void SyncTile(int i, InteractionPiece piece, bool mobile, bool placing = false)
    {
        var definition = DefinitionFor(piece);
        if (_objects[i] && _objects[i].Definition != definition)
        {
            _objectPool.Release(_objects[i]);
            _objects[i] = null;
        }
        if (definition)
        {
            if (!_objects[i])
                _objects[i] = _objectPool.Get(definition, _faces[(int)CubeBoard.FaceOf(i)], LocalPosition(i));
            var item = _objects[i];
            item.transform.localPosition = LocalPosition(i);
            item.transform.rotation = Quaternion.identity;
            item.transform.localScale = definition.Prefab.transform.localScale;
            if (placing || piece != InteractionPiece.Npc) item.ResetAppearance();
            if (item.Visual) item.Visual.SetMobile(mobile);
            if (piece == InteractionPiece.Puddle && !item.TryGetComponent<PuddleReflectionMask>(out _))
                item.gameObject.AddComponent<PuddleReflectionMask>();
        }
        SyncGoal(i, _interaction.Goals[i], piece, placing);
        if (!placing && _run == null && IsInteractionPlaying && _interaction != null &&
            !_interaction.HasKnockback && _trapFeedback)
        {
            bool visible = _player.GetComponent<SpriteRenderer>().enabled && (!_preview || !_preview.IsPreviewing);
            if (i == _interaction.Player)
            {
                var ground = _faces[(int)CubeBoard.FaceOf(i)].TransformPoint(LocalPosition(i));
                _trapFeedback.SetStandingState(ground, DisplayedPlayerPiece(i, piece), visible);
                SyncWaterReflection(i, _orientation, visible, triggerEntry: true);
            }
            else if (_waterReflection && i == SouthTile(_interaction.Player, _orientation))
            {
                SyncWaterReflection(_interaction.Player, _orientation, visible, triggerEntry: false);
            }
        }
        _transition.Register(i, _tiles[i], _objects[i] ? _objects[i].Renderer : null,
            _goals[i] ? _goals[i].Renderer : null);
    }

    /// <summary>목표 지점(깃발) 인스턴스를 점유물과 독립적으로 유지하고 겹침 투명도를 갱신합니다.</summary>
    /// <param name="i">갱신할 칸 번호입니다.</param>
    /// <param name="hasGoal">이 칸이 목표 지점이면 true입니다.</param>
    /// <param name="piece">현재 칸에 표시 중인 점유물입니다.</param>
    /// <param name="placing">최초 배치 또는 복구로 클리어 강조를 초기화할지 여부입니다.</param>
    private void SyncGoal(int i, bool hasGoal, InteractionPiece piece, bool placing)
    {
        var goalDefinition = hasGoal ? _objectPool.Catalog.Find(MapObjectType.Goal) : null;
        if (_goals[i] && _goals[i].Definition != goalDefinition)
        {
            if (_goals[i].TryGetComponent<Goal>(out var oldView)) oldView.ResetVisualState();
            _objectPool.Release(_goals[i]);
            _goals[i] = null;
        }
        if (!goalDefinition) return;

        bool rented = !_goals[i];
        if (rented)
            _goals[i] = _objectPool.Get(goalDefinition, _faces[(int)CubeBoard.FaceOf(i)], LocalPosition(i));
        var goal = _goals[i];
        goal.transform.localPosition = LocalPosition(i);
        goal.transform.rotation = Quaternion.identity;
        goal.transform.localScale = goalDefinition.Prefab.transform.localScale;
        if (placing || rented)
        {
            goal.ResetAppearance();
            if (goal.TryGetComponent<Goal>(out var view)) view.ResetVisualState();
        }
        ApplyGoalOverlap(i, piece);
    }

    /// <summary>배치된 모든 깃발의 겹침 반투명 상태와 면 전환 기준 색상을 최신 위치에 맞춥니다.</summary>
    private void RefreshGoalOverlaps()
    {
        if (_interaction == null) return;
        for (int i = 0; i < _goals.Length; i++)
        {
            if (!_goals[i]) continue;
            ApplyGoalOverlap(i, _interaction.Cells[i]);
            _transition.RegisterGoal(i, _goals[i].Renderer);
        }
    }

    /// <summary>지정한 깃발 칸이 점유물 또는 캐릭터와 겹치는지 판정해 앞쪽 반투명 오버레이를 반영합니다.</summary>
    /// <param name="i">검사할 칸 번호입니다.</param>
    /// <param name="piece">현재 해당 칸에 표시 중인 점유물입니다.</param>
    private void ApplyGoalOverlap(int i, InteractionPiece piece)
    {
        var goal = _goals[i];
        if (!goal) return;
        bool overlapped = IsGoalOverlapped(i, piece);
        if (goal.TryGetComponent<Goal>(out var view))
            view.SetOverlapped(overlapped, _goalOverlapAlpha);
        else
        {
            var color = goal.Renderer.color;
            color.a = overlapped ? _goalOverlapAlpha : 1f;
            goal.Renderer.color = color;
            goal.Renderer.sortingOrder = overlapped ? Goal.OverlapSortingOrder : 0;
        }
    }

    /// <summary>지정한 깃발 칸에 다른 오브젝트, 플레이어, 관찰자 또는 NPC가 겹쳐 있는지 확인합니다.</summary>
    /// <param name="i">검사할 칸 번호입니다.</param>
    /// <param name="piece">현재 해당 칸에 표시 중인 점유물입니다.</param>
    /// <returns>깃발 위에 다른 대상이 있으면 true입니다.</returns>
    private bool IsGoalOverlapped(int i, InteractionPiece piece)
    {
        if (piece != Empty) return true;
        if (_interaction == null) return false;
        if (_run == null)
        {
            int playerTile = _interaction.HasKnockback && IsInteractionPlaying
                ? _interaction.Knockback.Start : _interaction.Player;
            return playerTile == i;
        }
        return _observerIndex == i || _run.Position == i;
    }

    /// <summary>면 전환으로 새로 나타날 도착 면에 배치용 NPC가 있으면 회전 시작 전에 시선을 미리 맞춥니다.</summary>
    /// <param name="incomingFace">회전으로 화면에 진입할 도착 면입니다.</param>
    /// <param name="incomingOrientation">도착 면이 정면에 놓였을 때의 화면 회전 상태입니다.</param>
    private void PrepareNpcFacing(FaceType incomingFace, CubeOrientation incomingOrientation)
    {
        if (_run != null || _npcStart < 0 || CubeBoard.FaceOf(_npcStart) != incomingFace) return;
        RefreshNpcFacing(incomingFace, incomingOrientation);
    }

    /// <summary>배치 중 화면이 회전해도 실제 출발 방향을 화면에 맞춰 표시합니다.</summary>
    /// <param name="playRestart">최초 시작 또는 사망 자동 복구 시 등장 애니메이션을 재생할지 여부입니다.</param>
    private void RefreshNpcFacing(bool playRestart = false) => RefreshNpcFacing(CurrentFace, _orientation, playRestart);

    /// <summary>관찰 중인 면의 방향에 맞춰 NPC의 출발 방향을 표시합니다.</summary>
    /// <param name="face">표시 중인 면입니다.</param>
    /// <param name="orientation">화면에서 면이 돌아간 정도입니다.</param>
    /// <param name="playRestart">보이는 면에 NPC가 있을 때 등장 애니메이션을 재생할지 여부입니다.</param>
    private void RefreshNpcFacing(FaceType face, CubeOrientation orientation, bool playRestart = false)
    {
        if (_npcStart < 0 || !_objects[_npcStart].TryGetComponent<Npc>(out var npc)) return;
        bool visible = CubeBoard.FaceOf(_npcStart) == face;
        int turns = visible ? orientation.QuarterTurns : 0;
        var heading = (CubeEdge)(((int)InitialHeading + turns) & 3);
        if (playRestart && visible) npc.PlayRestart(heading);
        else npc.ResetState(heading);
    }

    #endregion
}
