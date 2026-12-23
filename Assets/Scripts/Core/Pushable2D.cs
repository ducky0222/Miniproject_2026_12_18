using UnityEngine;

/// <summary>플레이어의 이동 진행률에 맞춰 밀 수 있는 오브젝트들의 위치를 보간합니다.</summary>
[RequireComponent(typeof(BoxCollider2D))]
public sealed class Pushable2D : MonoBehaviour
{
    #region Constants and Fields

    // 플레이어와 함께 보간할 상자의 출발 위치입니다.
    private Vector3 _start;
    // 밀기가 끝났을 때 상자가 도달할 위치입니다.
    private Vector3 _target;

    #endregion

    #region Public Methods

    /// <summary>밀어지는 오브젝트의 현재 위치와 밀기 목적지를 저장합니다.</summary>
    /// <param name="offset">월드 좌표 기준 이동 변위입니다.</param>
    public void BeginPush(Vector2 offset)
    {
        _start = transform.position;
        _target = _start + (Vector3)offset;
    }

    /// <summary>상자를 시작점과 목적지 사이에 배치합니다.</summary>
    /// <param name="progress">0에서 1 사이의 보간 진행률입니다.</param>
    public void SetProgress(float progress) => transform.position = Vector3.Lerp(_start, _target, progress);

    #endregion
}
