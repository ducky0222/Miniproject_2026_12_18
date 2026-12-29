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
        }
    }

    /// <summary>상호작용 칸을 카탈로그의 분류와 세부 번호로 변환합니다.</summary>
    /// <param name="p">현재 칸의 점유물입니다.</param>
    /// <param name="goal">빈칸일 때 목표 지점을 표시할지 결정합니다.</param>
    /// <returns>표시할 정의이며 표시 대상이나 일치하는 정의가 없으면 null입니다.</returns>
    private MapObjectDefinition DefinitionFor(InteractionPiece p, bool goal)
    {
        var catalog = _objectPool.Catalog;
        if (p == Empty) return goal ? catalog.Find(MapObjectType.Goal) : null;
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
        var face = CubeBoard.FaceOf(state.Player);
        if (face != CurrentFace)
        {
            _faces[(int)CurrentFace].gameObject.SetActive(false);
            CurrentFace = face;
            _faces[(int)face].gameObject.SetActive(true);
            _orientation = default;
            _faces[(int)face].localRotation = Quaternion.identity;
        }
        if (!animate || !_visualPlayer.Prepare(this, state.Events))
            SyncObjectsInstant(state, placing);
        _player.transform.position = _faces[(int)face].TransformPoint(LocalPosition(state.Player));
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

    /// <summary>중간 연출은 표시만 바꾸고 판정 보드는 최종 상태로 유지합니다.</summary>
    private void SyncTile(int i, InteractionPiece piece, bool mobile, bool placing = false)
    {
        var definition = DefinitionFor(piece, _interaction.Goals[i]);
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
        }
        _transition.Register(i, _tiles[i], _objects[i] ? _objects[i].Renderer : null);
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
