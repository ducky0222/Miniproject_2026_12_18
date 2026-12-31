using UnityEngine;

/// <summary>목표 타일의 강조 색상과 다른 오브젝트와 겹칠 때의 반투명 오버레이 표시를 관리합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class Goal : MonoBehaviour
{
    #region Constants and Fields

    // 겹침 시 플레이어(2)와 실행 중 NPC(3)보다 앞쪽에서 반투명하게 표시할 정렬 순서입니다.
    internal const int OverlapSortingOrder = 4;

    // 겹침과 강조 색상을 적용할 렌더러입니다.
    private SpriteRenderer _renderer;
    // 풀 재사용 시 복구할 원본 색상과 정렬 순서입니다.
    private Color _originalColor;
    private int _originalOrder;
    // 현재 다른 오브젝트나 캐릭터와 같은 칸에 겹쳐 있는지 나타냅니다.
    private bool _overlapped;
    // 겹쳤을 때 원본 불투명도에 곱할 비율입니다.
    private float _overlapAlpha = 1f;
    // 스테이지 클리어 강조 색상이 적용 중인지 나타냅니다.
    private bool _celebrating;

    #endregion

    #region Internal Methods

    /// <summary>성공 판정이 확정된 프레임에 한 번 호출합니다. 겹침 반투명은 유지합니다.</summary>
    internal void Celebrate()
    {
        EnsureCached();
        _celebrating = true;
        ApplyVisual();
    }

    /// <summary>다른 오브젝트나 캐릭터와의 겹침 여부에 따라 앞쪽 반투명 오버레이를 전환합니다.</summary>
    /// <param name="overlapped">같은 칸에 점유물, 플레이어 또는 NPC가 있으면 true입니다.</param>
    /// <param name="overlapAlpha">겹쳤을 때 원본 불투명도에 곱할 비율(0~1)입니다.</param>
    internal void SetOverlapped(bool overlapped, float overlapAlpha)
    {
        EnsureCached();
        _overlapped = overlapped;
        _overlapAlpha = Mathf.Clamp01(overlapAlpha);
        ApplyVisual();
    }

    /// <summary>재배치 또는 풀 반환 시 클리어 강조와 겹침 표시를 초기 상태로 되돌립니다.</summary>
    internal void ResetVisualState()
    {
        EnsureCached();
        _celebrating = false;
        _overlapped = false;
        _overlapAlpha = 1f;
        ApplyVisual();
    }

    #endregion

    #region Private Methods

    /// <summary>최초 접근 시 렌더러와 원본 외형 값을 한 번만 캐싱합니다.</summary>
    private void EnsureCached()
    {
        if (_renderer) return;
        _renderer = GetComponent<SpriteRenderer>();
        _originalColor = _renderer.color;
        _originalOrder = _renderer.sortingOrder;
    }

    /// <summary>현재 강조 및 겹침 상태에 맞춰 색상, 불투명도, 정렬 순서를 반영합니다.</summary>
    private void ApplyVisual()
    {
        var color = _celebrating ? new Color(1f, 0.84f, 0.25f, _originalColor.a) : _originalColor;
        if (_overlapped) color.a *= _overlapAlpha;
        _renderer.color = color;
        _renderer.sortingOrder = _overlapped ? OverlapSortingOrder : _originalOrder;
    }

    #endregion
}
