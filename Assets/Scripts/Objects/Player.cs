using UnityEngine;

/// <summary>화면 방향과 확정된 이동 결과에 맞춰 플레이어 애니메이션을 표시합니다.</summary>
[RequireComponent(typeof(Animator))]
public sealed class Player : MonoBehaviour
{
    #region Constants and Fields

    /// <summary>Animator의 Action 정수값에 대응하는 동작입니다.</summary>
    public enum PlayerAction { Idle = 0, Walk = 1, Push = 2, Turn = 3, Knockback = 4 }
    /// <summary>Animator의 Direction 정수값에 대응하는 화면 방향입니다.</summary>
    public enum PlayerDirection { Down = 0, Left = 1, Right = 2, Up = 3 }

    // 동작 전환에 사용할 Animator 파라미터 ID입니다.
    private static readonly int ActionHash = Animator.StringToHash("Action");
    // 시선 변경에 사용할 Animator 파라미터 ID입니다.
    private static readonly int DirectionHash = Animator.StringToHash("Direction");
    // 같은 도착 방향이라도 시작 방향에 따라 다른 회전 클립을 선택합니다.
    private static readonly int PreviousDirectionHash = Animator.StringToHash("PreviousDirection");
    // 걷기와 밀기에는 영향을 주지 않는 회전 전용 속도입니다.
    private static readonly int TurnSpeedHash = Animator.StringToHash("TurnSpeed");
    // 4방향 넉백 클립의 재생 길이를 통일할 전용 속도입니다.
    private static readonly int KnockbackSpeedHash = Animator.StringToHash("KnockbackSpeed");
    // 방향 enum 순서에 맞춰 회전 클립의 이름을 해석합니다.
    private const string DirectionCodes = "DLRU";
    // 원본 길이를 한 번만 읽어 방향 조합별로 보관합니다.
    private readonly float[,] _turnLengths = new float[4, 4];
    // 방향별 넉백 클립 길이를 보관해 4방향 재생 시간을 일치시킵니다.
    private readonly float[] _knockbackLengths = new float[4];
    // 직각 방향으로 돌 때의 실제 재생 시간입니다.
    [Header("방향 전환 설정")]
    [Tooltip("90도 회전 후 이동하기까지 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _turn90Duration = 0.15f;
    // 반대 방향으로 돌 때의 실제 재생 시간입니다.
    [Tooltip("180도 회전 후 이동하기까지 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _turn180Duration = 0.22f;
    // 장애물 생성으로 밀려날 때 넉백 애니메이션과 슬라이드를 맞출 시간입니다.
    [Header("넉백 설정")]
    [Tooltip("장애물 생성으로 플레이어가 한 칸 밀려나는 데 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.05f)] private float _knockbackDuration = 0.32f;
    // 활성화와 이동 시 표시 상태를 동기화할 Animator입니다.
    private Animator _animator;
    // 평지에서는 기존 Animator의 자동 재생을 유지합니다.
    private readonly EdgeStepAnimation _edgeStep = new();

    #endregion

    #region Public Properties

    /// <summary>재활성화 시 복원할 마지막 동작입니다.</summary>
    public PlayerAction CurrentAction { get; private set; }
    /// <summary>대기 상태에서도 유지하는 화면 기준 시선입니다.</summary>
    public PlayerDirection CurrentDirection { get; private set; }
    /// <summary>가장 최근 회전을 시작할 때 바라보던 화면 방향입니다.</summary>
    public PlayerDirection PreviousDirection { get; private set; }
    /// <summary>한 칸 넉백 애니메이션과 위치 이동에 공통으로 사용하는 시간(초)입니다.</summary>
    internal float KnockbackDuration => Mathf.Max(0.05f, _knockbackDuration);

    #endregion

    #region Public Methods

    /// <summary>새 배치를 시작할 때 아래를 바라보는 대기 상태로 되돌립니다.</summary>
    public void ResetState()
    {
        PreviousDirection = PlayerDirection.Down;
        SetAnimation(PlayerAction.Idle, PlayerDirection.Down);
    }

    /// <summary>방향이 달라질 때만 기존 시선을 저장하고 해당 클립의 재생 배율을 설정합니다.</summary>
    /// <param name="screen">입력이 가리키는 화면 기준 방향입니다.</param>
    /// <returns>제자리 회전 시간(초)입니다. 같은 방향이거나 클립이 없으면 0입니다.</returns>
    internal float BeginTurn(CubeEdge screen)
    {
        var target = ToDirection(screen);
        float length = _turnLengths[(int)CurrentDirection, (int)target];
        if (target == CurrentDirection || length <= 0f) return 0f;
        PreviousDirection = CurrentDirection;
        // enum 순서에서 반대 방향인 아래·위와 왼쪽·오른쪽은 합이 모두 3입니다.
        bool opposite = (int)target + (int)PreviousDirection == 3;
        float duration = Mathf.Max(0.01f, opposite ? _turn180Duration : _turn90Duration);
        _animator.SetInteger(PreviousDirectionHash, (int)PreviousDirection);
        _animator.SetFloat(TurnSpeedHash, length / duration);
        SetAnimation(PlayerAction.Turn, target);
        return duration;
    }

    /// <summary>시선은 유지하고 걷기나 밀기 동작을 종료합니다.</summary>
    public void Idle() => SetAnimation(PlayerAction.Idle, CurrentDirection);

    /// <summary>막힌 대상에 힘을 주는 짧은 밀기 시도 동작을 시작합니다.</summary>
    /// <param name="screen">밀기를 시도하는 화면 기준 방향입니다.</param>
    internal void BeginBlockedPush(CubeEdge screen) => SetAnimation(PlayerAction.Push, ToDirection(screen));

    /// <summary>충돌한 장애물을 마주보는 시선으로 넉백 애니메이션을 1회 재생합니다.</summary>
    /// <param name="facingScreen">플레이어가 바라볼 화면 기준 방향입니다.</param>
    /// <returns>실제 넉백 재생 시간(초)입니다.</returns>
    internal float BeginKnockback(CubeEdge facingScreen) => BeginKnockback(facingScreen, KnockbackDuration);

    /// <summary>지정한 재생 시간에 맞춰 넉백 애니메이션 속도를 조절해 1회 재생합니다.</summary>
    /// <param name="facingScreen">플레이어가 바라볼 화면 기준 방향입니다.</param>
    /// <param name="duration">목표 재생 시간(초)입니다.</param>
    /// <returns>실제 적용한 넉백 재생 시간(초)입니다.</returns>
    internal float BeginKnockback(CubeEdge facingScreen, float duration)
    {
        var target = ToDirection(facingScreen);
        float clamped = Mathf.Max(0.02f, duration);
        float length = _knockbackLengths[(int)target];
        if (length > 0f) _animator.SetFloat(KnockbackSpeedHash, length / clamped);
        SetAnimation(PlayerAction.Knockback, target);
        return clamped;
    }

    /// <summary>한 걸음에 한 주기를 재생하며 모서리에서 반대쪽 발을 디딥니다.</summary>
    internal void SampleEdgeStep(float progress)
    {
        if (CurrentAction != PlayerAction.Walk && CurrentAction != PlayerAction.Push) return;
        // 11프레임 중 위쪽은 4번, 나머지는 3번부터 발이 낮아지는 구간입니다.
        float contact = CurrentDirection == PlayerDirection.Up ? 4.5f : 3.5f;
        _edgeStep.Sample(_animator, (int)CurrentDirection, CurrentAction == PlayerAction.Push,
            progress - 0.5f + contact / 11f);
    }

    internal void EndEdgeStep() => _edgeStep.Restore();

    /// <summary>이동 판정에 맞춰 시선과 동작을 정합니다. 막힌 경우에도 시선은 바뀝니다.</summary>
    /// <param name="screen">화면 기준 입력 방향입니다.</param>
    /// <param name="moved">이번 걸음을 시작할 수 있는지 나타냅니다.</param>
    /// <param name="pushed">이동 시 밀기 동작을 사용할지 나타냅니다.</param>
    public void ShowStep(CubeEdge screen, bool moved, bool pushed)
    {
        var action = !moved ? PlayerAction.Idle : pushed ? PlayerAction.Push : PlayerAction.Walk;
        SetAnimation(action, ToDirection(screen));
    }

    #endregion

    #region Private Methods

    /// <summary>회전과 이동에 동일한 화면 방향을 적용합니다.</summary>
    /// <param name="screen">큐브 회전을 반영하기 전 화면 방향입니다.</param>
    /// <returns>Animator가 사용하는 방향 값입니다.</returns>
    private static PlayerDirection ToDirection(CubeEdge screen) => screen switch
    {
        CubeEdge.North => PlayerDirection.Up,
        CubeEdge.East => PlayerDirection.Right,
        CubeEdge.West => PlayerDirection.Left,
        _ => PlayerDirection.Down
    };

    /// <summary>달라진 파라미터만 Animator에 전달한 뒤 표시 상태를 보관합니다.</summary>
    /// <param name="action">표시할 동작입니다.</param>
    /// <param name="direction">화면에서 바라볼 방향입니다.</param>
    private void SetAnimation(PlayerAction action, PlayerDirection direction)
    {
        EndEdgeStep();
        if (CurrentDirection != direction) _animator.SetInteger(DirectionHash, (int)direction);
        if (CurrentAction != action) _animator.SetInteger(ActionHash, (int)action);
        CurrentDirection = direction;
        CurrentAction = action;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>첫 활성화 전에 애니메이션을 제어할 컴포넌트를 확보합니다.</summary>
    private void Awake()
    {
        _animator = GetComponent<Animator>();
        var controller = _animator.runtimeAnimatorController;
        if (!controller) return;
        foreach (var clip in controller.animationClips)
        {
            if (!clip) continue;
            string key = clip.name;
            if (key.StartsWith("Player_Knockback_"))
            {
                int dir = key switch
                {
                    "Player_Knockback_Down" => (int)PlayerDirection.Down,
                    "Player_Knockback_Left" => (int)PlayerDirection.Left,
                    "Player_Knockback_Right" => (int)PlayerDirection.Right,
                    "Player_Knockback_Up" => (int)PlayerDirection.Up,
                    _ => -1
                };
                if (dir >= 0) _knockbackLengths[dir] = clip.length;
                continue;
            }
            if (key.Length != 8 || !key.StartsWith("Turn_") || key[6] != '_') continue;
            int from = DirectionCodes.IndexOf(key[5]);
            int to = DirectionCodes.IndexOf(key[7]);
            if (from >= 0 && to >= 0) _turnLengths[from, to] = clip.length;
        }
    }

    private void OnDisable() => EndEdgeStep();

    /// <summary>다시 활성화될 때 저장된 방향과 동작을 Animator에 반영합니다.</summary>
    private void OnEnable()
    {
        _animator.SetInteger(DirectionHash, (int)CurrentDirection);
        _animator.SetInteger(ActionHash, (int)CurrentAction);
    }

    #endregion
}
