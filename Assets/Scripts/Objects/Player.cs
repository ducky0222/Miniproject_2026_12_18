using UnityEngine;

/// <summary>화면 방향과 확정된 이동 결과에 맞춰 플레이어 애니메이션을 표시합니다.</summary>
[RequireComponent(typeof(Animator))]
public sealed class Player : MonoBehaviour
{
    #region Constants and Fields

    public enum PlayerAction { Idle = 0, Walk = 1, Push = 2 }
    public enum PlayerDirection { Down = 0, Left = 1, Right = 2, Up = 3 }

    private static readonly int ActionHash = Animator.StringToHash("Action");
    private static readonly int DirectionHash = Animator.StringToHash("Direction");
    private Animator _animator;

    #endregion

    #region Public Properties

    public PlayerAction CurrentAction { get; private set; }
    public PlayerDirection CurrentDirection { get; private set; }

    #endregion

    #region Public Methods

    public void ResetState() => SetAnimation(PlayerAction.Idle, PlayerDirection.Down);

    public void Idle() => SetAnimation(PlayerAction.Idle, CurrentDirection);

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

    private void SetAnimation(PlayerAction action, PlayerDirection direction)
    {
        if (CurrentDirection != direction) _animator.SetInteger(DirectionHash, (int)direction);
        if (CurrentAction != action) _animator.SetInteger(ActionHash, (int)action);
        CurrentDirection = direction;
        CurrentAction = action;
    }

    #endregion

    #region MonoBehaviour Methods

    private void Awake() => _animator = GetComponent<Animator>();

    private void OnEnable()
    {
        _animator.SetInteger(DirectionHash, (int)CurrentDirection);
        _animator.SetInteger(ActionHash, (int)CurrentAction);
    }

    #endregion
}
