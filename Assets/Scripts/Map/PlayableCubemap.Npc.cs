using UnityEngine;

/// <summary>실행 직전의 보드는 보존하고 NPC와 관찰자만 이동시킵니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // 면 회전 시간은 기존 큐브 전환 설정을 사용합니다.
    [Tooltip("평지에서 NPC가 한 칸 이동하는 시간입니다. 단위는 초입니다.")]
    [SerializeField, Min(0.05f)] private float _npcSeconds = 0.35f;
    [Tooltip("90도 회전 시간 중 제자리에서 정지해 도는 비율(0~1)입니다. 0이면 정지 없이 즉시 이동하며 회전하고, 0.5이면 회전 절반부터 이동을 겹쳐 시작합니다.")]
    [SerializeField, Range(0f, 1f)] private float _turnMoveStartRatio = 0.5f;
    // 배치 시의 원래 알파값에 곱합니다.
    [Tooltip("NPC 실행 중 플레이어의 불투명도 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _observerAlpha = 0.35f;
    [Tooltip("Npc가 몇 번 같은 경로를 반복할 시 실패하는 것에 대해 수치를 정합니다.")] 
    [SerializeField, Min(2f)] private int _minTick = 2;

    // 배치에 필수 항목이 없거나 중복되면 시작을 막습니다.
    private int _npcStart = -1;
    // 배치 중에는 실행 기록과 이동 인스턴스가 없습니다.
    private NpcRun _run;
    private Npc _actor;
    // 사망이나 성공 후에도 원래 배치와 같은 화면 방향을 복원합니다.
    private CubeOrientation _savedOrientation;
    // NPC를 따라갈 때 현재 걸음의 화면 변위와 경과 시간입니다.
    private Vector3 _npcOffset;
    private float _npcTime;
    // 회전 애니메이션의 남은 시간과 제자리에서 대기할 남은 시간입니다.
    private float _npcTurnRemaining;
    private float _npcTurnHoldRemaining;
    // 실행 중 플레이어는 보드 점유를 변경하지 않는 관찰자입니다.
    private SpriteRenderer _observer;
    private Color _playerColor;
    private PlayerMoveInput _observerInput;
    private int _observerIndex;
    private float _observerDelay;
    // 실패 복구 후에도 마지막 원인을 패널에 남깁니다.
    private string _lastResult;

    #endregion

    /// <summary>배치를 불러올 때 확정한 NPC의 최초 진행 방향입니다.</summary>
    private CubeEdge InitialHeading { get; set; }

    /// <summary>NPC 자동 이동이 진행 중인 상태인지 나타냅니다.</summary>
    internal bool IsNpcRunning => _run != null && _run.State == NpcState.Moving &&
        (!_manager || _manager.CurrentState == GameState.NpcRunning);

    /// <summary>NPC 이동 일시정지 후 관찰 모드인지 나타냅니다.</summary>
    internal bool IsObserving => _run != null && _manager && _manager.CurrentState == GameState.Observing;

    /// <summary>NPC 등장 또는 사망 후 자동 복구 재등장 애니메이션이 재생 중이면 true입니다.</summary>
    internal bool IsNpcRestarting => _run == null && _npcStart >= 0 && _objects[_npcStart] &&
        _objects[_npcStart].TryGetComponent<Npc>(out var npc) && npc.IsRestarting;

    /// <summary>NPC 실행 중 수동으로 다른 면을 확인하거나 전환하는 중이면 참입니다.</summary>
    private bool IsNpcManualView => IsNpcRunning && _preview && _preview.IsPreviewing;

    /// <summary>맵에 NPC와 목표가 하나씩 있고 진행 중인 동작이 없으면 시작할 수 있습니다.</summary>
    public bool CanStartNpc => CanAcceptStep && (!_manager || _manager.Can(GameAction.StartNpc, true)) &&
        _npcStart >= 0 && (uint)InitialHeading < 4;

    /// <summary>NPC 시작 버튼 외형을 활성 색으로 유지할지 나타냅니다. 배치 중 이동·회전·일시정지·팝업에서도 색을 유지합니다.</summary>
    internal bool CanDisplayStartNpc
    {
        get
        {
            if (_interaction == null || _run != null || _npcStart < 0 || (uint)InitialHeading >= 4) return false;
            if (!_manager) return true;
            return _manager.CurrentState is GameState.Placement or GameState.PlacementPaused;
        }
    }

    /// <summary>복귀할 실행 직전 배치가 있으면 true입니다.</summary>
    public bool CanRestoreRun => !_dialogOpen && _run != null && (!_manager ||
        (!_manager.IsNotifying && _manager.Can(GameAction.Restart)));

    #region Public Methods

    /// <summary>Unity 버튼의 OnClick에서 NPC 출발을 요청합니다. 중복 요청은 무시합니다.</summary>
    public void RequestNpcStart() => StartNpc();

    /// <summary>스테이지 성공 연출 또는 해금을 연결할 때 구독합니다.</summary>
    public event System.Action StageCleared;

    /// <summary>배치의 이동 및 연쇄 반응이 모두 끝난 경우에만 실행을 시작합니다.</summary>
    /// <returns>새 경로 기록을 만들고 관찰 모드로 전환하면 true입니다.</returns>
    public bool StartNpc()
    {
        if (!CanStartNpc) return false;
        var item = _objects[_npcStart];
        if (!item || !item.TryGetComponent(out _actor)) return false;
        _savedOrientation = _orientation;
        _observerOrientation = _orientation;
        _run = new NpcRun(_interaction, _npcStart, InitialHeading)
        {
            MinOverloadTick = _minTick
        };
        _lastResult = null;
        _player.CancelMapStep();
        _observer = _player.GetComponent<SpriteRenderer>();
        _observerInput = _player.GetComponent<PlayerMoveInput>();
        _playerColor = _observer.color;
        _observerIndex = _interaction.Player;
        _observerDelay = 0f;
        // SYS-02/06: NPC 시작 시에는 일반 외형을 유지하고 관찰 모드 진입 시 반투명화합니다.
        _observer.color = _playerColor;
        _transition.Register(_npcStart, _tiles[_npcStart], null, _goals[_npcStart] ? _goals[_npcStart].Renderer : null);
        item.transform.SetParent(transform, true);
        _actor.Begin(item.Renderer);
        Focus(CubeBoard.FaceOf(_npcStart), default);
        _actor.ResetState(InitialHeading);
        bool showPlayer = CubeBoard.FaceOf(_observerIndex) == CurrentFace;
        _observer.enabled = showPlayer;
        var observerPos = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_observerIndex));
        if (!_trapFeedback) _player.transform.position = observerPos;
        else if (showPlayer) _trapFeedback.SnapStandingState(observerPos, _interaction.Cells[_observerIndex], active: true);
        else _trapFeedback.SuppressImmediate(observerPos);
        SyncWaterReflection(_observerIndex, _orientation, showPlayer, triggerEntry: false);
        _actor.Display(transform.TransformPoint(LocalPosition(_npcStart)));
        RefreshGoalOverlaps();
        if (_manager) _manager.TryTransition(GameAction.StartNpc, true);
        PrepareNpc();
        CommitBoard();
        return true;
    }

    /// <summary>수동 재시작과 사망 연출 종료 시 시작 직전의 보드를 다시 표시합니다.</summary>
    public void RestoreRun()
    {
        if (CanRestoreRun) RestoreBoard(GameAction.Restart);
    }

    /// <summary>복구한 배치와 화면이 일치한 뒤에만 입력을 다시 허용합니다.</summary>
    /// <param name="reason">수동 재시작 또는 실패 연출 종료입니다.</param>
    private void RestoreBoard(GameAction reason)
    {
        RestorePlacement(_run.Board, _savedOrientation, playNpcRestart: reason == GameAction.Recovered);
        if (_manager) _manager.TryTransition(reason);
    }

    /// <summary>실행 복귀와 행동 취소에서 같은 방식으로 보드 및 화면을 복원합니다.</summary>
    /// <param name="saved">행동 전 확정된 보드입니다.</param>
    /// <param name="orientation">플레이어의 원래 화면 방향입니다.</param>
    /// <param name="playNpcRestart">사망 후 자동 복구처럼 NPC 재등장 애니메이션을 재생할지 여부입니다.</param>
    private void RestorePlacement(InteractionBoard saved, CubeOrientation orientation, bool playNpcRestart = false)
    {
        ShowBoard(saved, InitialHeading, restoring: true);
        Focus(CubeBoard.FaceOf(saved.Player), orientation);
        RefreshNpcFacing(playRestart: playNpcRestart);
        SyncPlayerTrapFeedback(snap: true);
        CommitBoard();
    }

    #endregion

    #region Private Methods

    /// <summary>점유물과 도착지점을 독립적으로 세어 중첩된 목표도 검증합니다.</summary>
    /// <param name="state">화면에 적용할 확정 보드입니다.</param>
    private void FindActors(InteractionBoard state)
    {
        int npcs = 0, goals = 0;
        for (int i = 0; i < state.Cells.Length; i++)
        {
            if (state.Goals[i]) goals++;
            if (state.Cells[i] != InteractionPiece.Npc) continue;
            _npcStart = i;
            npcs++;
        }
        if (npcs != 1 || goals != 1) _npcStart = -1;
    }

    /// <summary>배치 변경 전에 NPC를 원래 면에 돌려놓고 플레이어 표시를 복원합니다.</summary>
    private void EndRun()
    {
        _npcTurnRemaining = 0f;
        _npcTurnHoldRemaining = 0f;
        _lastResult = null;
        if (_run == null) return;
        if (_actor) _actor.GetComponent<SpriteRenderer>().enabled = true;
        _actor.ResetState(InitialHeading);
        Place(_actor.transform, _run.Start);
        _observer.enabled = true;
        _observer.color = _playerColor;
        _run = null;
        _actor = null;
        if (_trapFeedback && _player) _trapFeedback.SuppressImmediate(_player.transform.position);
        if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
    }

    /// <summary>실행 시작과 복구 시 추적 대상의 면을 즉시 표시합니다.</summary>
    /// <param name="face">추적 대상이 있는 면입니다.</param>
    /// <param name="orientation">복원할 화면 회전입니다.</param>
    private void Focus(FaceType face, CubeOrientation orientation)
    {
        CurrentFace = face;
        _orientation = orientation;
        for (var i = 0; i < _faces.Length; i++)
        {
            _faces[i].gameObject.SetActive(i == (int)face);
            _faces[i].localRotation = i == (int)face
                ? Quaternion.AngleAxis(-90 * orientation.QuarterTurns, Vector3.forward) : Quaternion.identity;
        }
        for (var i = 0; i < _objects.Length; i++)
        {
            if (_objects[i]) _objects[i].transform.rotation = Quaternion.identity;
            if (_goals[i]) _goals[i].transform.rotation = Quaternion.identity;
        }
    }

    /// <summary>면을 넘어갈 걸음은 플레이어와 동일한 방향 변환으로 회전을 준비합니다.</summary>
    private void PrepareNpc()
    {
        _npcTime = 0f;
        _npcTurnRemaining = 0f;
        _npcTurnHoldRemaining = 0f;
        if (_run.State != NpcState.Moving)
        {
            if (_run.State == NpcState.Cleared) _actor.BeginVictory();
            else
            {
                if (_manager) _manager.TryTransition(GameAction.Fail);
                _actor.BeginDeath(_run.State == NpcState.Trapped &&
                    _run.Board.Cells[_run.Position] == InteractionPiece.Hole);
            }
            return;
        }
        var screen = NpcScreenDirection(_run.Exit);
        _npcTurnRemaining = _actor.BeginTurn(screen);
        _npcTurnHoldRemaining = _npcTurnRemaining * Mathf.Clamp01(_turnMoveStartRatio);
        _npcOffset = StepVector(screen);
    }

    /// <summary>NPC의 면 기준 방향을 현재 추적 방향 기준의 화면 방향으로 변환합니다.</summary>
    /// <param name="localDirection">현재 면 기준 이동 방향입니다.</param>
    /// <returns>화면에 표시할 진행 방향입니다.</returns>
    private CubeEdge NpcScreenDirection(CubeEdge localDirection) =>
        (CubeEdge)(((int)localDirection + _orientation.QuarterTurns) & 3);

    /// <summary>지정한 면의 현재 회전을 반영해 NPC의 월드 위치를 맞춥니다.</summary>
    /// <param name="faceRoot">NPC가 위치한 면의 루트입니다.</param>
    private void PositionActorOnFace(Transform faceRoot)
    {
        if (!_actor || _run == null) return;
        if (_run.State != NpcState.Moving)
        {
            _actor.Display(faceRoot.TransformPoint(LocalPosition(_run.Position)));
            return;
        }
        var step = _run.Step;
        float walk = Mathf.Max(0.05f, _npcSeconds);
        float distance = step.ChangesFace
            ? _transition.ApproachDistance * Mathf.Clamp01(_npcTime / (walk * 0.5f))
            : Mathf.Clamp01(_npcTime / walk);
        _actor.Display(faceRoot.TransformPoint(LocalPosition(step.Start) + StepVector(_run.Exit) * distance));
    }

    /// <summary>수동 확인이 끝난 면에 NPC가 위치하면 현재 화면 방향으로 자동 추적을 재개합니다.</summary>
    /// <param name="face">수동 전환이 완료된 표시 면입니다.</param>
    /// <param name="orientation">표시 면의 현재 회전 상태입니다.</param>
    /// <returns>자동 추적을 즉시 재개하면 true입니다.</returns>
    internal bool TryResumeNpcTracking(FaceType face, CubeOrientation orientation)
    {
        if (!IsNpcRunning || face != CurrentFace) return false;
        float half = Mathf.Max(0.05f, _npcSeconds) * 0.5f;
        if (_run.Step.ChangesFace && _npcTime >= half) return false;

        _orientation = orientation;
        var screen = NpcScreenDirection(_run.Exit);
        _npcOffset = StepVector(screen);
        if (_actor)
        {
            _actor.GetComponent<SpriteRenderer>().enabled = true;
            if (_npcTurnRemaining <= 0f)
            {
                _actor.ResetState(screen);
                _actor.Walk();
            }
            PositionActorOnFace(_faces[(int)CurrentFace]);
        }
        DisplayObserver();
        return true;
    }

    /// <summary>한 프레임에 최대 한 번 도착을 확정하며 사망 시 짧은 연출 뒤 복구합니다.</summary>
    /// <param name="delta">일시정지를 반영한 경과 초입니다.</param>
    private void TickNpc(float delta)
    {
        if (_manager && !_manager.Can(GameAction.MoveNpc) && _manager.CurrentState != GameState.Failure) return;
        if (_run.State == NpcState.Cleared) return;
        if (_run.State == NpcState.Moving && _run.IsOverloaded) _actor.TickOverload(delta);
        if (_npcTurnRemaining > 0f)
        {
            _npcTurnRemaining = Mathf.Max(0f, _npcTurnRemaining - delta);
            if (_npcTurnRemaining <= 0f)
                _actor.Walk();
        }
        if (_npcTurnHoldRemaining > 0f)
        {
            var wait = Mathf.Min(delta, _npcTurnHoldRemaining);
            _npcTurnHoldRemaining -= wait;
            delta -= wait;
            if (delta <= 0f)
            {
                if (!IsNpcManualView) DisplayObserver();
                return;
            }
        }
        float previousTime = _npcTime;
        _npcTime += delta;
        if (_run.State != NpcState.Moving)
        {
            if (!_actor.AdvanceDeath()) return;
            var reason = RunLabel;
            RestoreBoard(GameAction.Recovered);
            _lastResult = reason + " · 배치 복구 완료";
            return;
        }

        var step = _run.Step;
        float walk = Mathf.Max(0.05f, _npcSeconds);
        float half = walk * 0.5f;
        float rotate = step.ChangesFace ? _transition.Duration : 0f;
        if (IsNpcManualView)
        {
            TickNpcOffscreen(walk, rotate);
            return;
        }
        var origin = _faces[(int)CurrentFace].TransformPoint(LocalPosition(step.Start));
        if (step.ChangesFace && previousTime < half && _npcTime >= half)
        {
            _actor.Display(origin);
            _nextOrientation = CubeOrientation.Align(NpcScreenDirection(_run.Exit), step.Arrival);
            _transition.Prepare(step, _faces, _nextOrientation, _npcOffset, _actor.transform, isNpc: true);
            BeginViewTransition();
        }
        float distance;
        if (!step.ChangesFace || _npcTime < half)
        {
            DisplayObserver();
            distance = step.ChangesFace
                ? _transition.ApproachDistance * Mathf.Clamp01(_npcTime / half)
                : Mathf.Clamp01(_npcTime / walk);
            _actor.Display(origin + _npcOffset * distance);
        }
        else if (_npcTime < half + rotate)
        {
            _observer.enabled = false;
            if (_trapFeedback && _trapFeedback.IsFeedbackActive)
                _trapFeedback.SuppressImmediate(_player.transform.position);
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            _actor.Display(_transition.Rotate((_npcTime - half) / rotate));
            distance = _transition.WalkProgress;
        }
        else
        {
            if (CurrentFace != CubeBoard.FaceOf(step.Target))
            {
                _transition.Complete();
                CurrentFace = CubeBoard.FaceOf(step.Target);
                _orientation = _nextOrientation;
            }
            DisplayObserver();
            var end = _faces[(int)CurrentFace].TransformPoint(LocalPosition(step.Target));
            float remaining = Mathf.Clamp01((walk + rotate - _npcTime) / half);
            distance = 1f - _transition.ApproachDistance * remaining;
            _actor.Display(end - _npcOffset * (1f - distance));
        }
        if (_npcTime < walk + rotate)
        {
            if (step.ChangesFace) _actor.SampleEdgeStep(EdgeGait(distance, _npcTime / (walk + rotate)));
            return;
        }
        float overflow = _npcTime - (walk + rotate);
        if (step.ChangesFace) _actor.EndEdgeStep();
        _run.Arrive();
        RefreshGoalOverlaps();
        PrepareNpc();
        CommitBoard();
        CompleteClearIfNeeded();
        if (overflow > 0.0001f && _run != null && _run.State == NpcState.Moving && !IsNpcManualView)
            ApplyStepOverflow(overflow);
    }

    /// <summary>칸 도착 프레임의 미세 잔여 시간을 다음 걸음 또는 회전에 이월해 프레임 단위 끊김을 제거합니다.</summary>
    /// <param name="overflow">직전 걸음 완료 후 남은 경과 시간(초)입니다.</param>
    private void ApplyStepOverflow(float overflow)
    {
        float walk = Mathf.Max(0.05f, _npcSeconds);
        float carried = Mathf.Min(overflow, walk * 0.45f);
        if (_npcTurnRemaining > 0f)
        {
            _npcTurnRemaining = Mathf.Max(0f, _npcTurnRemaining - carried);
            if (_npcTurnRemaining <= 0f)
                _actor.Walk();
        }
        if (_npcTurnHoldRemaining > 0f)
        {
            float wait = Mathf.Min(carried, _npcTurnHoldRemaining);
            _npcTurnHoldRemaining -= wait;
            carried -= wait;
            if (carried <= 0f) return;
        }

        var step = _run.Step;
        _npcTime = carried;
        var origin = _faces[(int)CurrentFace].TransformPoint(LocalPosition(step.Start));
        float distance = step.ChangesFace
            ? _transition.ApproachDistance * Mathf.Clamp01(_npcTime / (walk * 0.5f))
            : Mathf.Clamp01(_npcTime / walk);
        _actor.Display(origin + _npcOffset * distance);
    }

    /// <summary>다른 면을 수동 확인하는 동안 화면 전환을 건드리지 않고 NPC 이동과 추적 복귀를 처리합니다.</summary>
    /// <param name="walk">평지 한 칸 이동 시간(초)입니다.</param>
    /// <param name="rotate">면 경계 이동 시 포함할 회전 시간(초)입니다.</param>
    private void TickNpcOffscreen(float walk, float rotate)
    {
        var step = _run.Step;
        var actorRenderer = _actor.GetComponent<SpriteRenderer>();
        if (!_preview.IsRotating && CurrentFace == _displayFace && (!step.ChangesFace || _npcTime < walk * 0.5f))
        {
            if (TryResumeNpcTracking(_displayFace, _displayOrientation))
            {
                _preview.AdoptCurrentView();
                CommitBoard();
                return;
            }
        }
        actorRenderer.enabled = false;
        if (_npcTime < walk + rotate) return;

        if (step.ChangesFace)
        {
            var screen = NpcScreenDirection(_run.Exit);
            CurrentFace = CubeBoard.FaceOf(step.Target);
            _orientation = CubeOrientation.Align(screen, step.Arrival);
        }
        _run.Arrive();
        RefreshGoalOverlaps();
        if (_run.State != NpcState.Moving)
        {
            _preview.CancelPreview(publish: false);
            Focus(CurrentFace, _orientation);
            actorRenderer.enabled = true;
            _actor.Display(_faces[(int)CurrentFace].TransformPoint(LocalPosition(_run.Position)));
            DisplayObserver();
            PrepareNpc();
            CommitBoard();
            CompleteClearIfNeeded();
            return;
        }

        if (!_preview.IsRotating && CurrentFace == _displayFace)
        {
            _orientation = _displayOrientation;
            _preview.AdoptCurrentView();
            actorRenderer.enabled = true;
            _actor.Display(_faces[(int)CurrentFace].TransformPoint(LocalPosition(_run.Position)));
            DisplayObserver();
            PrepareNpc();
            CommitBoard();
            return;
        }

        PrepareNpc();
        actorRenderer.enabled = false;
        if (!_preview.IsRotating) CommitView(_displayFace, _displayOrientation, boardChanged: true);
    }

    /// <summary>NPC가 도착지점에 도달했을 때 성공 연출과 상태 전환을 처리합니다.</summary>
    private void CompleteClearIfNeeded()
    {
        if (_run.State != NpcState.Cleared) return;
        RefreshGoalOverlaps();
        var goal = _goals[_run.Position];
        if (goal && goal.TryGetComponent<Goal>(out var view))
        {
            view.Celebrate();
            _transition.RegisterGoal(_run.Position, goal.Renderer);
        }
        if (_manager) _manager.TryTransition(GameAction.Clear);
        StageCleared?.Invoke();
    }

    /// <summary>관찰 중에는 배치 보드를 건드리지 않고 관찰자 좌표와 화면만 바꿉니다.</summary>
    /// <param name="delta">입력 반복 간격에서 차감할 초입니다.</param>
    private void Observe(float delta)
    {
        if (_pauseMenuOpen || (_preview && _preview.IsPreviewing)) return;
        _observerDelay -= delta;
        if (_observerDelay <= 0 && CubeBoard.FaceOf(_observerIndex) == CurrentFace && _observerInput)
        {
            var input = _observerInput.Direction;
            if (input != Vector2.zero)
            {
                var edge = GetScreenDirection(input);
                _observerIndex = CubeBoard.Advance(_observerIndex, _orientation.ToLocalDirection(edge), out var arrival);
                var face = CubeBoard.FaceOf(_observerIndex);
                if (face != CurrentFace) ShowObserverFace(face, CubeOrientation.Align(edge, arrival));
                _observerOrientation = _orientation;
                _observerDelay = 0.2f;
                DisplayObserver();
                RefreshGoalOverlaps();
                CommitBoard();
                return;
            }
        }
        DisplayObserver();
    }

    /// <summary>NPC 추적 중에도 플레이어 위치와 함정 부유를 유지하되 다른 면에서는 숨깁니다.</summary>
    private void DisplayObserver()
    {
        bool show = CubeBoard.FaceOf(_observerIndex) == CurrentFace;
        _observer.enabled = show;
        if (!show)
        {
            if (_trapFeedback && _trapFeedback.IsFeedbackActive)
                _trapFeedback.SuppressImmediate(_player.transform.position);
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            return;
        }

        var ground = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_observerIndex));
        if (!_trapFeedback)
        {
            _player.transform.position = ground;
            return;
        }
        if (IsObserving)
        {
            _trapFeedback.SuppressImmediate(ground);
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            return;
        }

        var piece = _interaction.Cells[_observerIndex];
        if (!_trapFeedback.IsFeedbackActive || _trapFeedback.CurrentTrap != piece)
            _trapFeedback.SnapStandingState(ground, piece, active: true);
        else
            _trapFeedback.UpdateGroundPosition(ground);
        SyncWaterReflection(_observerIndex, _orientation, visible: true, triggerEntry: false);
    }

    #endregion
}
