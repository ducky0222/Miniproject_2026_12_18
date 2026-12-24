using UnityEngine;

/// <summary>실행 직전의 보드는 보존하고 NPC와 관찰자만 이동시킵니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // 면 회전 시간은 기존 큐브 전환 설정을 사용합니다.
    [Tooltip("평지에서 NPC가 한 칸 이동하는 시간입니다. 단위는 초입니다.")]
    [SerializeField, Min(0.05f)] private float _npcSeconds = 0.35f;
    // 배치 시의 원래 알파값에 곱합니다.
    [Tooltip("NPC 실행 중 플레이어의 불투명도 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _observerAlpha = 0.35f;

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
    // 회전 중에는 보간 시간을 진행시키지 않습니다.
    private float _npcTurnRemaining;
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

    /// <summary>맵에 NPC와 목표가 하나씩 있고 진행 중인 동작이 없으면 시작할 수 있습니다.</summary>
    public bool CanStartNpc => CanAcceptStep &&
        _npcStart >= 0 && (uint)InitialHeading < 4;

    /// <summary>복귀할 실행 직전 배치가 있으면 true입니다.</summary>
    public bool CanRestoreRun => _run != null;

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
        _run = new NpcRun(_interaction, _npcStart, InitialHeading);
        _lastResult = null;
        _player.CancelMapStep();
        _observer = _player.GetComponent<SpriteRenderer>();
        _observerInput = _player.GetComponent<PlayerMoveInput>();
        _playerColor = _observer.color;
        _observerIndex = _interaction.Player;
        _observerDelay = 0f;
        _observer.color = _playerColor * new Color(1, 1, 1, _observerAlpha);
        _transition.Register(_npcStart, _tiles[_npcStart], null);
        item.transform.SetParent(transform, true);
        _actor.Begin(item.Renderer);
        Focus(CubeBoard.FaceOf(_npcStart), default);
        _actor.ResetState(InitialHeading);
        _observer.enabled = CubeBoard.FaceOf(_observerIndex) == CurrentFace;
        _player.transform.position = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_observerIndex));
        _actor.Display(transform.TransformPoint(LocalPosition(_npcStart)));
        PrepareNpc();
        return true;
    }

    /// <summary>수동 재시작과 사망 연출 종료 시 시작 직전의 보드를 다시 표시합니다.</summary>
    public void RestoreRun()
    {
        if (_run == null) return;
        var saved = _run.Board;
        var orientation = _savedOrientation;
        ShowBoard(saved, InitialHeading);
        Focus(CubeBoard.FaceOf(saved.Player), orientation);
        RefreshNpcFacing();
        _player.transform.position = _faces[(int)CurrentFace].TransformPoint(LocalPosition(saved.Player));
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
        _lastResult = null;
        if (_run == null) return;
        _actor.ResetState(InitialHeading);
        Place(_actor.transform, _run.Start);
        _observer.enabled = true;
        _observer.color = _playerColor;
        _run = null;
        _actor = null;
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
            if (_objects[i]) _objects[i].transform.rotation = Quaternion.identity;
    }

    /// <summary>면을 넘어갈 걸음은 플레이어와 동일한 방향 변환으로 회전을 준비합니다.</summary>
    private void PrepareNpc()
    {
        _npcTime = 0f;
        _npcTurnRemaining = 0f;
        if (_run.State != NpcState.Moving)
        {
            if (_run.State == NpcState.Cleared) _actor.Idle();
            else _actor.BeginDeath(_run.State == NpcState.Trapped &&
                _run.Board.Cells[_run.Position] == InteractionPiece.Hole);
            return;
        }
        var screen = (CubeEdge)(((int)_run.Exit + _orientation.QuarterTurns) & 3);
        _npcTurnRemaining = _actor.BeginTurn(screen);
        _npcOffset = screen switch
        {
            CubeEdge.North => Vector3.up, CubeEdge.East => Vector3.right,
            CubeEdge.South => Vector3.down, _ => Vector3.left
        };
        if (!_run.Step.ChangesFace) return;
        _nextOrientation = CubeOrientation.Align(screen, _run.Step.Arrival);
        _transition.Prepare(_run.Step, _faces, _nextOrientation, _npcOffset, _actor.transform, isNpc: true);
    }

    /// <summary>한 프레임에 최대 한 번 도착을 확정하며 사망 시 짧은 연출 뒤 복구합니다.</summary>
    /// <param name="delta">일시정지를 반영한 경과 초입니다.</param>
    private void TickNpc(float delta)
    {
        if (_run.State == NpcState.Cleared) return;
        if (_run.State == NpcState.Moving && _run.IsOverloaded) _actor.TickOverload(delta);
        if (_npcTurnRemaining > 0f)
        {
            var wait = Mathf.Min(delta, _npcTurnRemaining);
            _npcTurnRemaining -= wait;
            if (_npcTurnRemaining > 0f)
            {
                Observe(delta);
                return;
            }
            _actor.Walk();
            delta -= wait;
        }
        _npcTime += delta;
        if (_run.State != NpcState.Moving)
        {
            if (!_actor.AdvanceDeath()) return;
            var reason = RunLabel;
            RestoreRun();
            _lastResult = reason + " · 배치 복구 완료";
            return;
        }

        var step = _run.Step;
        float walk = Mathf.Max(0.05f, _npcSeconds);
        float half = walk * 0.5f;
        float rotate = step.ChangesFace ? _transition.Duration : 0f;
        var origin = _faces[(int)CurrentFace].TransformPoint(LocalPosition(step.Start));
        float distance;
        if (!step.ChangesFace || _npcTime < half)
        {
            Observe(delta);
            distance = step.ChangesFace
                ? _transition.ApproachDistance * Mathf.Clamp01(_npcTime / half)
                : Mathf.Clamp01(_npcTime / walk);
            _actor.Display(origin + _npcOffset * distance);
        }
        else if (_npcTime < half + rotate)
        {
            _observer.enabled = false;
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
            Observe(delta);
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
        if (step.ChangesFace) _actor.EndEdgeStep();
        _run.Arrive();
        PrepareNpc();
        if (_run.State != NpcState.Cleared) return;
        var goal = _objects[_run.Position];
        if (goal && goal.TryGetComponent<Goal>(out var view)) view.Celebrate();
        _actor.GetComponent<SpriteRenderer>().color = new Color(1f, 0.87f, 0.32f);
        StageCleared?.Invoke();
    }

    /// <summary>표시 중인 면에 있을 때만 관찰자를 이동시키며 맵과 추적 대상은 유지합니다.</summary>
    /// <param name="delta">입력 반복 간격에서 차감할 초입니다.</param>
    private void Observe(float delta)
    {
        _observerDelay -= delta;
        if (_observerDelay <= 0 && CubeBoard.FaceOf(_observerIndex) == CurrentFace && _observerInput)
        {
            var input = _observerInput.Direction;
            if (input != Vector2.zero)
            {
                var edge = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
                    ? input.x > 0 ? CubeEdge.East : CubeEdge.West
                    : input.y > 0 ? CubeEdge.North : CubeEdge.South;
                _observerIndex = CubeBoard.Advance(_observerIndex, _orientation.ToLocalDirection(edge), out _);
                _observerDelay = 0.2f;
            }
        }
        _observer.enabled = CubeBoard.FaceOf(_observerIndex) == CurrentFace;
        if (_observer.enabled)
            _player.transform.position = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_observerIndex));
    }

    #endregion
}
