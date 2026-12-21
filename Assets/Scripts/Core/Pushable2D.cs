using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class Pushable2D : MonoBehaviour
{
    #region Constants and Fields

    private Vector3 _start;
    private Vector3 _target;

    #endregion

    #region Public Methods

    public void BeginPush(Vector2 offset)
    {
        _start = transform.position;
        _target = _start + (Vector3)offset;
    }

    public void SetProgress(float progress)
    {
        transform.position = Vector3.Lerp(_start, _target, progress);
    }

    #endregion
}
