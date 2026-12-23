using UnityEngine;

/// <summary>화면 방향과 확정된 이동 결과에 맞춰 플레이어 애니메이션을 표시합니다.</summary>
[RequireComponent(typeof(Animator))]
public sealed class Player : MonoBehaviour
{
    #region Constants and Fields

    /// <summary>Animator의 Action 정수값에 대응하는 동작입니다.</summary>
    public enum PlayerAction { Idle = 0, Walk = 1, Push = 2 }
    /// <summary>Animator의 Direction 정수값에 대응하는 화면 방향입니다.</summary>
    public enum PlayerDirection { Down = 0, Left = 1, Right = 2, Up = 3 }

    // 동작 전환에 사용할 Animator 파라미터 ID입니다.
    private static readonly int ActionHash = Animator.StringToHash("Action");
    // 시선 변경에 사용할 Animator 파라미터 ID입니다.
    private static readonly int DirectionHash = Animator.StringToHash("Direction");
    // 활성화와 이동 시 표시 상태를 동기화할 Animator입니다.
    private Animator _animator;

    #endregion

    #region Public Properties

    /// <summary>재활성화 시 복원할 마지막 동작입니다.</summary>
    public PlayerAction CurrentAction { get; private set; }
    /// <summary>대기 상태에서도 유지하는 화면 기준 시선입니다.</summary>
    public PlayerDirection CurrentDirection { get; private set; }

    #endregion

    #region Public Methods

    /// <summary>새 배치를 시작할 때 아래를 바라보는 대기 상태로 되돌립니다.</summary>
    public void ResetState() => SetAnimation(PlayerAction.Idle, PlayerDirection.Down);

    /// <summary>시선은 유지하고 걷기나 밀기 동작을 종료합니다.</summary>
    public void Idle() => SetAnimation(PlayerAction.Idle, CurrentDirection);

    /// <summary>이동 판정에 맞춰 시선과 동작을 정합니다. 막힌 경우에도 시선은 바뀝니다.</summary>
    /// <param name="screen">화면 기준 입력 방향입니다.</param>
    /// <param name="moved">이번 걸음을 시작할 수 있는지 나타냅니다.</param>
    /// <param name="pushed">이동 시 밀기 동작을 사용할지 나타냅니다.</param>
    public void ShowStep(CubeEdge screen, bool moved, bool pushed)
    {
        var direction = screen switch
        {
            CubeEdge.North => PlayerDirection.Up,
            CubeEdge.East => PlayerDirection.Right,
            CubeEdge.West => PlayerDirection.Left,
            _ => PlayerDirection.Down
        };
        var action = !moved ? PlayerAction.Idle : pushed ? PlayerAction.Push : PlayerAction.Walk;
        SetAnimation(action, direction);
    }

    #endregion

    #region Private Methods

    /// <summary>달라진 파라미터만 Animator에 전달한 뒤 표시 상태를 보관합니다.</summary>
    /// <param name="action">표시할 동작입니다.</param>
    /// <param name="direction">화면에서 바라볼 방향입니다.</param>
    private void SetAnimation(PlayerAction action, PlayerDirection direction)
    {
        if (CurrentDirection != direction) _animator.SetInteger(DirectionHash, (int)direction);
        if (CurrentAction != action) _animator.SetInteger(ActionHash, (int)action);
        CurrentDirection = direction;
        CurrentAction = action;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>첫 활성화 전에 애니메이션을 제어할 컴포넌트를 확보합니다.</summary>
    private void Awake() => _animator = GetComponent<Animator>();

    /// <summary>다시 활성화될 때 저장된 방향과 동작을 Animator에 반영합니다.</summary>
    private void OnEnable()
    {
        _animator.SetInteger(DirectionHash, (int)CurrentDirection);
        _animator.SetInteger(ActionHash, (int)CurrentAction);
    }

    #endregion
}
