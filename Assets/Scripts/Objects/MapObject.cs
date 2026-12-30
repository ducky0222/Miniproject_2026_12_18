using UnityEngine;

/// <summary>맵 배치 인스턴스의 정의와 원래 표시 상태를 관리합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class MapObject : MonoBehaviour, IPoolable
{
    #region Constants and Fields

    // 배치와 면 전환 때 외형을 바꿀 렌더러입니다.
    private SpriteRenderer _renderer;
    // 재사용 시 복구할 프리팹의 색상입니다.
    private Color _originalColor;
    // 재사용 시 복구할 기본 이미지입니다.
    private Sprite _originalSprite;
    // 재사용 시 복구할 정렬 순서입니다.
    private int _originalOrder;

    #endregion

    #region Public Properties

    /// <summary>이번 배치에 연결된 정의입니다.</summary>
    public MapObjectDefinition Definition { get; internal set; }
    /// <summary>면 전환과 상호작용 표시를 조절할 렌더러입니다.</summary>
    public SpriteRenderer Renderer => _renderer;
    /// <summary>공통 맵 연출을 사용하지 않는 프리팹에서는 null입니다.</summary>
    public MapObjectVisual Visual { get; private set; }
    /// <summary>밀기 대상에서만 사용하는 이동 이펙트입니다. 그 외에는 null입니다.</summary>
    internal MapObjectMoveEffect MoveEffect { get; private set; }
    /// <summary>물웅덩이에서만 사용하는 수면 반사 마스크입니다. 그 외에는 null입니다.</summary>
    internal PuddleReflectionMask PuddleMask { get; private set; }

    #endregion

    #region Internal Methods

    /// <summary>대여를 유지한 채 재배치할 때 원본 렌더러 상태를 복원합니다.</summary>
    internal void ResetAppearance()
    {
        _renderer.color = _originalColor;
        // 일반 이동으로 보드를 동기화할 때 대기 클립의 현재 프레임을 유지합니다.
        if (!Visual || !Visual.IsAnimating) _renderer.sprite = _originalSprite;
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
            Visual = GetComponent<MapObjectVisual>();
            MoveEffect = GetComponent<MapObjectMoveEffect>();
            PuddleMask = GetComponent<PuddleReflectionMask>();
        }
        if (MoveEffect) MoveEffect.Stop();
        if (Visual) Visual.ResetVisual();
        ResetAppearance();
    }

    /// <summary>이전 배치에 대한 참조를 해제합니다.</summary>
    public void OnReturn()
    {
        if (MoveEffect) MoveEffect.Stop();
        if (Visual) Visual.ResetVisual();
        if (!PuddleMask && TryGetComponent(out PuddleReflectionMask mask)) PuddleMask = mask;
        if (PuddleMask) PuddleMask.DisableMask();
        Definition = null;
    }

    #endregion
}
