using UnityEngine;

/// <summary>큐브맵을 사용하지 않는 Scene에서 Collider로 이동과 상자 밀기를 판정합니다.</summary>
[RequireComponent(typeof(BoxCollider2D), typeof(PlayerMoveInput), typeof(Movement2D))]
public sealed class PlayerPush2D : MonoBehaviour
{
    #region Constants and Fields

    // 단일 장애물과 중복 점유를 구분하는 재사용 충돌 버퍼입니다.
    private readonly Collider2D[] _hits = new Collider2D[2];
    // 밀기 판정에서 트리거를 제외합니다.
    private readonly ContactFilter2D _filter = new() { useTriggers = false };

    #endregion

    #region Public Methods

    /// <summary>인접 칸과 상자 너머의 충돌 여부를 검사합니다.</summary>
    /// <param name="input">이동 입력입니다.</param>
    /// <param name="offset">화면 기준 한 칸 변위입니다.</param>
    /// <param name="box">함께 밀 상자입니다. 빈칸이면 null입니다.</param>
    /// <returns>이동할 수 있으면 true입니다. 성공한 경우에만 변위와 상자를 사용합니다.</returns>
    public bool TryPlanStep(Vector2 input, out Vector2 offset, out Pushable2D box)
    {
        offset = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
            ? Vector2.right * Mathf.Sign(input.x)
            : Vector2.up * Mathf.Sign(input.y);
        box = null;
        if (input == Vector2.zero) return false;

        var next = (Vector2)transform.position + offset;
        var count = CountObstacles(next);
        if (count == 0) return true;
        if (count != 1 || !_hits[0].TryGetComponent(out Pushable2D candidate)
            || !candidate.isActiveAndEnabled || CountObstacles(next + offset) != 0)
            return false;

        box = candidate;
        return true;
    }

    #endregion

    #region Private Methods

    /// <summary>이웃 칸의 경계를 제외하고 장애물 수를 최대 두 개까지 셉니다.</summary>
    /// <param name="center">검사할 칸의 월드 중심 좌표입니다.</param>
    /// <returns>트리거를 제외한 충돌 수이며 버퍼 크기인 2까지만 셉니다.</returns>
    private int CountObstacles(Vector2 center)
        => Physics2D.OverlapBox(center, Vector2.one * 0.9f, 0f, _filter, _hits);

    #endregion
}
