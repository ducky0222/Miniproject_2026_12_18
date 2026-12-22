using UnityEngine;

/// <summary>맵 배치 인스턴스의 정의와 원래 표시 상태를 관리합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class MapObject : MonoBehaviour, IPoolable
{
    #region Constants and Fields

    private SpriteRenderer _renderer;
    private Color _originalColor;
    private Sprite _originalSprite;
    private int _originalOrder;

    #endregion

    #region Public Properties

    public MapObjectDefinition Definition { get; internal set; }
    public SpriteRenderer Renderer => _renderer;

    #endregion

    #region Internal Methods

    /// <summary>대여를 유지한 채 재배치할 때 원본 렌더러 상태를 복원합니다.</summary>
    internal void ResetAppearance()
    {
        _renderer.color = _originalColor;
        _renderer.sprite = _originalSprite;
        _renderer.sortingOrder = _originalOrder;
        _renderer.enabled = true;
        _renderer.flipX = false;
        _renderer.flipY = false;
    }

    #endregion

    #region IPoolable Methods

    /// <summary>첫 대여 시 원본을 캐싱하고 재대여 시 표시 상태를 복원합니다.</summary>
    public void OnRent()
    {
        if (!_renderer)
        {
            _renderer = GetComponent<SpriteRenderer>();
            _originalColor = _renderer.color;
            _originalSprite = _renderer.sprite;
            _originalOrder = _renderer.sortingOrder;
        }
        ResetAppearance();
    }

    /// <summary>이전 배치에 대한 참조를 해제합니다.</summary>
    public void OnReturn() => Definition = null;

    #endregion
}
