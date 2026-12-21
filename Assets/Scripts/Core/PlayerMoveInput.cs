using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 입력값만 관장하는 클래스
/// </summary>
public sealed class PlayerMoveInput : MonoBehaviour
{
    #region Constants and Fields

    private InputAction _moveAction;

    #endregion

    #region Public Properties

    /// <summary>
    /// 게임 오브젝트가 활성화되어 있을 때만 입력값을 반환하고, 비활성화 상태에서는 Vector2.zero를 반환
    /// </summary>
    public Vector2 Direction => isActiveAndEnabled ? _moveAction.ReadValue<Vector2>() : Vector2.zero;

    #endregion

    #region MonoBehaviour Methods

    private void Awake()
    {
        // InputSystem에서 Player/Move 액션을 찾아서 _moveAction에 할당
        // throwIfNotFound: true 옵션을 사용하여 액션이 없으면 예외를 발생시킴
        _moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
    }

    #endregion
}
