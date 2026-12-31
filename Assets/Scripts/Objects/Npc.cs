using UnityEngine;

/// <summary>NPC의 화면 방향에 따라 대기, 보행, 직각 회전과 사망 연출을 제어합니다.</summary>
[RequireComponent(typeof(Animator))]
public class Npc : MonoBehaviour
{
    #region Constants and Fields

    /// <summary>플레이어와 같은 Animator 행동 번호를 사용하며 밀기는 제외합니다.</summary>
    public enum NpcAction { Idle = 0, Walk = 1, Turn = 3, Burst = 4, Fade = 5, Restart = 6, Victory = 7, Ghost = 8 }
    /// <summary>화면 방향별 Animator 파라미터 값입니다.</summary>
    public enum NpcDirection { Down, Left, Right, Up }

    // 행동과 시선을 바꿀 때 사용할 파라미터 ID를 미리 계산합니다.
    private static readonly int ActionHash = Animator.StringToHash("Action");
    private static readonly int DirectionHash = Animator.StringToHash("Direction");
    // 회전 전 시선과 클립별 속도를 회전 시작 시에만 전달합니다.
    private static readonly int PreviousHash = Animator.StringToHash("PreviousDirection");
    private static readonly int SpeedHash = Animator.StringToHash("TurnSpeed");
    // 등장·재등장 클립의 재생 속도를 목표 시간에 맞춥니다.
    private static readonly int RestartSpeedHash = Animator.StringToHash("RestartSpeed");
    // 승리 클립의 1주기 재생 속도를 목표 시간에 맞춥니다.
    private static readonly int VictorySpeedHash = Animator.StringToHash("VictorySpeed");
    // 방향별 원본 길이를 보관해 걷기 속도와 독립적으로 회전 시간을 맞춥니다.
    private readonly float[,] _lengths = new float[4, 4];
    // 방향별 등장·재등장 클립의 원본 길이를 보관합니다.
    private readonly float[] _restartLengths = new float[4];
    // 승리 클립의 원본 길이를 보관합니다.
    private float _victoryLength;
    // 사망 후 본체에서 재생할 영혼 클립의 길이와 속도 파라미터입니다.
    private float _ghostLength;
    private static readonly int GhostSpeedHash = Animator.StringToHash("GhostSpeed");
    // 본체의 동작과 함께 시작하는 자식 이펙트 상태입니다.
    private static readonly int SpawnHash = Animator.StringToHash("Base Layer.Spawn");
    private static readonly int WinHash = Animator.StringToHash("Base Layer.Win");
    // 사망 위치에서 영혼을 표시한 뒤 배치를 복구합니다.
    [Header("사망 및 이펙트 설정")]
    [Tooltip("폭발 또는 소멸 후 영혼을 표시하는 시간(초)입니다.")]
    [SerializeField, Min(0.05f)] private float _ghostDuration = 0.8f;
    // 본체와 동시에 재생할 자식의 애니메이터와 렌더러입니다.
    [Tooltip("Effect 자식의 Animator를 연결합니다.")]
    [SerializeField] private Animator _effectAnimator;
    [Tooltip("Effect 자식의 SpriteRenderer를 연결합니다.")]
    [SerializeField] private SpriteRenderer _effectRenderer;
    // 다음 타일로 이동하기 전에 제자리에서 회전할 시간입니다.
    [Header("방향 전환 설정")]
    [Tooltip("NPC가 90도 회전을 마치고 걷기까지 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _turn90Duration = 0.15f;
    // 최초 등장과 사망 후 자동 복구 시 재생할 연출 시간입니다.
    [Header("등장 연출 설정")]
    [Tooltip("NPC 등장 및 사망 후 재등장 애니메이션의 재생 시간(초)입니다.")]
    [SerializeField, Min(0.05f)] private float _restartDuration = 1f;
    // 도착지점 도달 후 반복 재생할 승리 애니메이션의 1주기 시간입니다.
    [Header("승리 연출 설정")]
    [Tooltip("도착지점 도달 시 승리 애니메이션 1주기의 재생 시간(초)입니다.")]
    [SerializeField, Min(0.05f)] private float _victoryDuration = 2f;
    // 네 번째 반복부터 사망 연출 직전까지 적용하는 경고 설정입니다.
    [Header("과부하 연출 설정")]
    [Tooltip("동일 경로가 네 번 반복되면 이 색으로 점멸합니다.")]
    [SerializeField] private Color _overloadColor = Color.red;
    [Tooltip("과부하 상태에서 초당 점멸하는 횟수입니다.")]
    [SerializeField, Min(0.1f)] private float _overloadFrequency = 3f;
    [Tooltip("원래 색상에 경고 색상을 섞는 최대 비율입니다. 0이면 색상이 변하지 않습니다.")]
    [SerializeField, Range(0f, 1f)] private float _overloadIntensity = 1f;
    // 풀에 반환할 때 복원할 원래 색과 경고 시작 후의 경과 시간입니다.
    private Color _baseColor;
    private float _overloadTime;
    // 전환 직전의 이전 상태를 완료로 오인하지 않도록 재생할 상태를 기억합니다.
    private int _deathStateHash;
    private int _restartStateHash;
    private int _victoryStateHash;
    private const string DirectionCodes = "DLRU";
    // 비활성 면에서 최초 방향을 받으면 활성화 시 적용합니다.
    private Animator _animator;
    // 면 이동 중 몸의 상하 움직임을 보행 진행률에 맞춥니다.
    private readonly EdgeStepAnimation _edgeStep = new();
    // 원소와 겹칠 때 NPC를 앞에 표시합니다.
    private SpriteRenderer _sprite;

    #endregion

    #region Public Properties

    /// <summary>현재 표시하는 행동입니다.</summary>
    public NpcAction CurrentAction { get; private set; }
    /// <summary>회전 중에는 회전이 끝날 때 바라볼 화면 방향입니다.</summary>
    public NpcDirection CurrentDirection { get; private set; }
    /// <summary>가장 최근 회전을 시작한 방향입니다.</summary>
    public NpcDirection PreviousDirection { get; private set; }
    /// <summary>등장 또는 사망 후 재등장 애니메이션이 재생 중이면 true입니다.</summary>
    public bool IsRestarting => CurrentAction == NpcAction.Restart;
    /// <summary>등장·재등장 애니메이션에 적용할 재생 시간(초)입니다.</summary>
    internal float RestartDuration => Mathf.Max(0.05f, _restartDuration);
    /// <summary>승리 애니메이션 1주기에 적용할 재생 시간(초)입니다.</summary>
    internal float VictoryDuration => Mathf.Max(0.05f, _victoryDuration);

    #endregion

    #region MonoBehaviour Methods

    /// <summary>처음 활성화될 때 컨트롤러에서 실제 회전·등장·승리 클립 길이를 읽습니다.</summary>
    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _sprite = GetComponent<SpriteRenderer>();
        var initialColor = _sprite.color;
        _baseColor = new Color(initialColor.r, initialColor.g, initialColor.b, 1f);
        var controller = _animator.runtimeAnimatorController;
        if (!controller) return;
        foreach (var clip in controller.animationClips)
        {
            if (!clip) continue;
            var key = clip.name;
            if (key == "Revive_D") { _restartLengths[(int)NpcDirection.Down] = clip.length; continue; }
            if (key == "Restart_L") { _restartLengths[(int)NpcDirection.Left] = clip.length; continue; }
            if (key == "Restart_R") { _restartLengths[(int)NpcDirection.Right] = clip.length; continue; }
            if (key == "Restart_U") { _restartLengths[(int)NpcDirection.Up] = clip.length; continue; }
            if (key == "NPC_Victory") { _victoryLength = clip.length; continue; }
            if (key == "NPC_Ghost") { _ghostLength = clip.length; continue; }
            if (key.Length != 8 || !key.StartsWith("Turn_") || key[6] != '_') continue;
            int from = DirectionCodes.IndexOf(key[5]);
            int to = DirectionCodes.IndexOf(key[7]);
            if (from >= 0 && to >= 0) _lengths[from, to] = clip.length;
        }
    }

    /// <summary>면 전환이나 재배치로 다시 표시될 때 저장된 시선을 즉시 복구합니다.</summary>
    private void OnEnable()
    {
        ApplyAnimation();
    }

    /// <summary>풀 반환 시 모서리 보행과 자식 이펙트를 정리합니다.</summary>
    private void OnDisable()
    {
        EndEdgeStep();
        StopEffect();
    }

    /// <summary>등장 완료 시 대기 전환, 승리 전 회전 완료 시 다음 회전 또는 승리 전환을 처리합니다.</summary>
    private void Update()
    {
        if (CurrentAction == NpcAction.Restart) AdvanceRestart();
        else if (_victoryStateHash != 0) AdvanceVictory();
        if (_effectAnimator && _effectAnimator.isActiveAndEnabled &&
            _effectAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
            StopEffect();
    }

    #endregion

    #region Internal Methods

    /// <summary>배치 및 재시작 시 회전 없이 최초 방향으로 대기합니다.</summary>
    /// <param name="screen">배치 방향을 현재 화면 방향으로 변환한 값입니다.</param>
    internal void ResetState(CubeEdge screen)
    {
        _deathStateHash = 0;
        _restartStateHash = 0;
        _victoryStateHash = 0;
        _overloadTime = 0f;
        if (_sprite) _sprite.color = _baseColor;
        PreviousDirection = CurrentDirection = ToDirection(screen);
        CurrentAction = NpcAction.Idle;
        ApplyAnimation();
    }

    /// <summary>최초 등장 또는 사망 후 자동 복구 시 1회 등장 애니메이션을 재생합니다.</summary>
    /// <param name="screen">배치 방향을 현재 화면 방향으로 변환한 값입니다.</param>
    internal void PlayRestart(CubeEdge screen)
    {
        _deathStateHash = 0;
        _victoryStateHash = 0;
        _overloadTime = 0f;
        if (_sprite) _sprite.color = _baseColor;
        PreviousDirection = CurrentDirection = ToDirection(screen);
        float length = _restartLengths[(int)CurrentDirection];
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController || length <= 0f)
        {
            _restartStateHash = 0;
            CurrentAction = NpcAction.Idle;
            ApplyAnimation();
            return;
        }
        _animator.SetFloat(RestartSpeedHash, length / RestartDuration);
        CurrentAction = NpcAction.Restart;
        _restartStateHash = Animator.StringToHash($"Restart_{DirectionCodes[(int)CurrentDirection]}");
        ApplyAnimation();
        PlayEffect(SpawnHash, RestartDuration);
    }

    /// <summary>등장 애니메이션 재생 완료 여부를 확인하고 끝나면 대기 상태로 전환합니다.</summary>
    /// <returns>등장 연출이 완료되어 대기 상태가 되었으면 true입니다.</returns>
    internal bool AdvanceRestart()
    {
        if (CurrentAction != NpcAction.Restart) return true;
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController)
        {
            _restartStateHash = 0;
            Idle();
            return true;
        }
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != _restartStateHash || state.normalizedTime < 1f) return false;
        _restartStateHash = 0;
        Idle();
        return true;
    }

    /// <summary>직각으로 꺾이는 경우에만 회전하고 직진은 보행을 이어갑니다.</summary>
    /// <param name="screen">다음 이동의 화면 기준 방향입니다.</param>
    /// <returns>이동 전 대기할 초입니다. 직진 또는 회전 클립이 없으면 0입니다.</returns>
    internal float BeginTurn(CubeEdge screen)
    {
        var target = ToDirection(screen);
        var length = _lengths[(int)CurrentDirection, (int)target];
        if (target == CurrentDirection || length <= 0f)
        {
            CurrentDirection = target;
            Walk();
            return 0f;
        }
        PreviousDirection = CurrentDirection;
        CurrentDirection = target;
        CurrentAction = NpcAction.Turn;
        float duration = Mathf.Max(0.01f, _turn90Duration);
        _animator.SetFloat(SpeedHash, length / duration);
        ApplyAnimation();
        return duration;
    }

    /// <summary>두 번의 상하 운동으로 출발, 모서리, 도착에서 몸이 가장 낮아지게 합니다.</summary>
    internal void SampleEdgeStep(float progress)
    {
        if (CurrentAction == NpcAction.Walk)
            _edgeStep.Sample(_animator, (int)CurrentDirection, false, progress * 2f);
    }

    internal void EndEdgeStep() => _edgeStep.Restore();

    /// <summary>현재 시선을 유지한 채 걷기를 시작합니다.</summary>
    internal void Walk()
    {
        CurrentAction = NpcAction.Walk;
        ApplyAnimation();
    }

    /// <summary>목표 도착과 사망 시 마지막 이동 방향으로 멈춥니다.</summary>
    internal void Idle()
    {
        CurrentAction = NpcAction.Idle;
        ApplyAnimation();
    }

    /// <summary>실행을 시작할 때 배치용 렌더러를 연결합니다.</summary>
    /// <param name="sprite">현재 대여한 NPC의 렌더러입니다.</param>
    internal void Begin(SpriteRenderer sprite)
    {
        _sprite = sprite;
        var color = sprite.color;
        _baseColor = new Color(color.r, color.g, color.b, 1f);
        _sprite.sortingOrder = 3;
    }

    /// <summary>한 칸 이동과 모서리 회전 중 계산된 월드 위치를 표시합니다.</summary>
    /// <param name="position">현재 프레임의 월드 좌표입니다.</param>
    internal void Display(Vector3 position) => transform.position = position;

    /// <summary>회전이나 면 전환 중에도 같은 주기로 과부하 경고를 표시합니다.</summary>
    internal void TickOverload(float delta)
    {
        _overloadTime += delta;
        float blend = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * _overloadFrequency * _overloadTime);
        _sprite.color = Color.Lerp(_baseColor, _overloadColor, blend * _overloadIntensity);
    }

    /// <summary>구멍은 현재 방향으로 사라지고, 그 외 사망은 아래를 향한 뒤 폭발합니다.</summary>
    internal void BeginDeath(bool fellIntoHole)
    {
        _victoryStateHash = 0;
        _sprite.color = _baseColor;
        if (!fellIntoHole && TryTurnTowardDown(out _deathStateHash)) return;
        CurrentAction = fellIntoHole ? NpcAction.Fade : NpcAction.Burst;
        _deathStateHash = Animator.StringToHash(fellIntoHole
            ? $"Fade_{DirectionCodes[(int)CurrentDirection]}" : "Burst");
        ApplyAnimation();
    }

    /// <summary>현재 회전이 끝나면 다음 연출로 넘어가고 사망 클립이 끝나면 true를 반환합니다.</summary>
    internal bool AdvanceDeath()
    {
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != _deathStateHash || state.normalizedTime < 1f) return false;
        if (CurrentAction == NpcAction.Turn)
        {
            BeginDeath(false);
            return false;
        }
        if (CurrentAction == NpcAction.Ghost || _ghostLength <= 0f) return true;
        CurrentAction = NpcAction.Ghost;
        _deathStateHash = Animator.StringToHash("Ghost");
        _animator.SetFloat(GhostSpeedHash, _ghostLength / Mathf.Max(0.05f, _ghostDuration));
        ApplyAnimation();
        return false;
    }

    /// <summary>도착지점 도달 시 아래를 향하도록 직각 회전한 뒤 승리 애니메이션을 반복 재생합니다.</summary>
    internal void BeginVictory()
    {
        _deathStateHash = 0;
        _restartStateHash = 0;
        _overloadTime = 0f;
        if (_sprite) _sprite.color = _baseColor;
        if (TryTurnTowardDown(out _victoryStateHash)) return;
        _victoryStateHash = 0;
        if (_animator && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController && _victoryLength > 0f)
            _animator.SetFloat(VictorySpeedHash, _victoryLength / VictoryDuration);
        CurrentAction = NpcAction.Victory;
        ApplyAnimation();
        PlayEffect(WinHash, VictoryDuration);
    }

    /// <summary>승리 전 아래 방향 회전이 끝나면 다음 회전 또는 승리 애니메이션으로 전환합니다.</summary>
    /// <returns>승리 애니메이션에 진입했으면 true입니다.</returns>
    internal bool AdvanceVictory()
    {
        if (CurrentAction == NpcAction.Victory) return true;
        if (_victoryStateHash == 0) return false;
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController)
        {
            BeginVictory();
            return CurrentAction == NpcAction.Victory;
        }
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != _victoryStateHash || state.normalizedTime < 1f) return false;
        BeginVictory();
        return CurrentAction == NpcAction.Victory;
    }

    #endregion

    #region Private Methods

    /// <summary>아래를 향하지 않은 경우 오른쪽을 경유해 직각 회전을 시작합니다.</summary>
    /// <param name="turnStateHash">시작한 회전 상태의 해시입니다.</param>
    /// <returns>회전을 시작했으면 true이고 이미 아래를 보거나 클립이 없으면 false입니다.</returns>
    private bool TryTurnTowardDown(out int turnStateHash)
    {
        turnStateHash = 0;
        if (CurrentDirection == NpcDirection.Down) return false;
        // 위에서 아래로 향할 때는 오른쪽을 거쳐 직각으로 두 번 회전합니다.
        var next = CurrentDirection == NpcDirection.Up ? CubeEdge.East : CubeEdge.South;
        if (BeginTurn(next) <= 0f) return false;
        turnStateHash = Animator.StringToHash(
            $"Turn_{DirectionCodes[(int)PreviousDirection]}_{DirectionCodes[(int)CurrentDirection]}");
        return true;
    }

    /// <summary>큐브의 화면 방향을 컨트롤러의 방향 번호로 변환합니다.</summary>
    /// <param name="screen">현재 화면 기준 진행 방향입니다.</param>
    /// <returns>NPC 상태 선택에 사용할 시선입니다.</returns>
    private static NpcDirection ToDirection(CubeEdge screen) => screen switch
    {
        CubeEdge.North => NpcDirection.Up,
        CubeEdge.West => NpcDirection.Left,
        CubeEdge.East => NpcDirection.Right,
        _ => NpcDirection.Down
    };

    /// <summary>비활성 면에서 보관 중인 상태는 다음 활성화 시 동기화합니다.</summary>
    private void ApplyAnimation()
    {
        StopEffect();
        EndEdgeStep();
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController) return;
        _animator.SetInteger(PreviousHash, (int)PreviousDirection);
        _animator.SetInteger(DirectionHash, (int)CurrentDirection);
        _animator.SetInteger(ActionHash, (int)CurrentAction);
        // 파라미터 변경 직후 상태를 즉시 평가해 회전·걷기 전환 시 1프레임 지연을 없앱니다.
        _animator.Update(0f);
    }

    /// <summary>본체보다 한 단계 앞에서 지정한 시간 동안 이펙트를 한 번 재생합니다.</summary>
    /// <param name="state">자식 애니메이터의 전체 상태 경로 해시입니다.</param>
    /// <param name="duration">본체 동작 한 주기의 길이(초)입니다.</param>
    private void PlayEffect(int state, float duration)
    {
        if (!_effectAnimator || !_effectRenderer || !_effectAnimator.runtimeAnimatorController ||
            !isActiveAndEnabled) return;
        _effectRenderer.sortingLayerID = _sprite.sortingLayerID;
        _effectRenderer.sortingOrder = _sprite.sortingOrder + 1;
        _effectAnimator.gameObject.SetActive(true);
        _effectAnimator.speed = 1f;
        _effectAnimator.Play(state, 0, 0f);
        _effectAnimator.Update(0f);
        _effectAnimator.speed = _effectAnimator.GetCurrentAnimatorStateInfo(0).length / duration;
    }

    /// <summary>동작이 끝나거나 중단되면 자식을 숨겨 마지막 프레임이 남지 않도록 합니다.</summary>
    private void StopEffect()
    {
        if (_effectAnimator && _effectAnimator.gameObject.activeSelf)
            _effectAnimator.gameObject.SetActive(false);
    }

    #endregion
}
