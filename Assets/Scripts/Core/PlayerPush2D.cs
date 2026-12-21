using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(PlayerMoveInput), typeof(Movement2D))]
public sealed class PlayerPush2D : MonoBehaviour
{
    #region Constants and Fields

    private readonly Collider2D[] _hits = new Collider2D[2];
    private readonly ContactFilter2D _filter = new() { useTriggers = false };

    #endregion

    #region Public Methods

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

    /// <summary>
    /// 인접한 칸의 경계가 검사 영역에 포함되지 않
    /// </summary>
    /// <param name="center"></param>
    /// <returns></returns>
    private int CountObstacles(Vector2 center) 
        => Physics2D.OverlapBox(center, Vector2.one * 0.9f, 0f, _filter, _hits);

    #endregion
}
