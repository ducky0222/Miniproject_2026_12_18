using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Input System의 Player/Move 액션에서 이동 벡터를 읽습니다.</summary>
public sealed class PlayerMoveInput : MonoBehaviour
{
    #region Constants and Fields

    // 이동 방향을 읽는 데 사용하는 입력 액션입니다.
    private InputAction _moveAction;

    #endregion

    #region Public Properties

    /// <summary>
    /// 게임 오브젝트가 활성화되어 있을 때만 입력값을 반환하고, 비활성화 상태에서는 Vector2.zero를 반환
    /// </summary>
    public Vector2 Direction => isActiveAndEnabled ? _moveAction.ReadValue<Vector2>() : Vector2.zero;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>프로젝트에 등록된 이동 액션을 캐싱합니다.</summary>
    private void Awake()
    {
        _moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
    }

    #endregion
}
