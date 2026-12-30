using UnityEngine;

/// <summary>캐릭터, 장애물, 원소, 함정과 깃발 아래에 부드러운 접촉 타원 그림자를 표시합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ObjectShadow : MonoBehaviour
{
    #region Constants and Fields

    // 모든 인스턴스가 공유하는 부드러운 원형 그라데이션 텍스처 해상도입니다.
    private const int BlobTextureSize = 64;
    // 도메인 재로드 없이 재실행할 때도 안전하게 공유 스프라이트를 관리합니다.
    private static Texture2D _sharedTexture;
    private static Sprite _sharedSprite;

    [Header("그림자 배치")]
    [Tooltip("부모 중심 기준 그림자의 로컬 위치 오프셋입니다.")]
    [SerializeField] private Vector2 _offset = new(0f, -0.36f);
    [Tooltip("그림자 타원의 가로·세로 크기(로컬 단위)입니다.")]
    [SerializeField] private Vector2 _size = new(0.60f, 0.24f);

    [Header("그림자 외형")]
    [Tooltip("그림자 색상과 최대 불투명도입니다. 부모 투명도에 비례해 자동 조절됩니다.")]
    [SerializeField] private Color _color = new(0f, 0f, 0f, 0.30f);
    [Tooltip("커스텀 그림자 스프라이트입니다. 비워 두면 부드러운 타원 그라데이션을 자동 공유합니다.")]
    [SerializeField] private Sprite _sprite;
    [Tooltip("켜면 부모 정렬 순서 변화와 무관하게 고정된 정렬 순서를 유지합니다(깃발 등).")]
    [SerializeField] private bool _useFixedOrder;
    [Tooltip("고정 정렬을 쓰지 않을 때 부모 sortingOrder에 더할 값입니다.")]
    [SerializeField] private int _sortingOrderOffset = -1;
    [Tooltip("고정 정렬을 켤 때 사용할 바닥 위 sortingOrder 값입니다.")]
    [SerializeField] private int _fixedSortingOrder = -1;

    [Header("부유 연동")]
    [Tooltip("부모가 바닥에서 1유닛 떠올랐을 때 그림자 크기를 줄이는 비율입니다.")]
    [SerializeField, Range(0f, 2f)] private float _elevationScaleFactor = 0.8f;
    [Tooltip("부모가 바닥에서 1유닛 떠올랐을 때 그림자 불투명도를 낮추는 비율입니다.")]
    [SerializeField, Range(0f, 3f)] private float _elevationAlphaFactor = 1.6f;

    // 표시 상태와 투명도·정렬 순서를 따라갈 부모 렌더러입니다.
    private SpriteRenderer _parent;
    // 런타임에 한 번 생성해 풀 재사용 시 함께 유지하는 그림자 자식 렌더러입니다.
    private SpriteRenderer _shadow;
    private Transform _shadowTransform;
    // 부유 연출로 부모가 바닥에서 떠 있는 높이(월드/로컬 단위)입니다.
    private float _elevation;
    // 구멍 위 등 바닥이 없는 칸에서 그림자를 강제로 숨길지 여부입니다.
    private bool _forceHidden;
    // 물웅덩이 등 지형별 추가 불투명도 배율입니다.
    private float _alphaScale = 1f;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>부모 렌더러를 캐싱하고 그림자 자식 오브젝트를 한 번 생성합니다.</summary>
    private void Awake() => EnsureShadow();

    /// <summary>풀 대여 또는 면 활성화 첫 프레임부터 그림자 위치와 투명도를 동기화합니다.</summary>
    private void OnEnable()
    {
        EnsureShadow();
        Sync();
    }

    /// <summary>부모가 비활성화될 때 그림자도 함께 숨기고 부유 보정을 초기화합니다.</summary>
    private void OnDisable()
    {
        _elevation = 0f;
        _forceHidden = false;
        _alphaScale = 1f;
        if (_shadow) _shadow.enabled = false;
    }

    /// <summary>면 전환 페이드, 관찰 반투명, 소멸 연출의 부모 상태를 매 프레임 반영합니다.</summary>
    private void LateUpdate() => Sync();

    /// <summary>플레이 중 인스펙터에서 크기·위치·투명도를 조정하면 즉시 반영합니다.</summary>
    private void OnValidate()
    {
        if (Application.isPlaying && _shadow) Sync();
    }

    /// <summary>런타임에 생성한 그림자 자식만 정리하며 공유 텍스처는 유지합니다.</summary>
    private void OnDestroy()
    {
        if (_shadow) Destroy(_shadow.gameObject);
    }

    #endregion

    #region Internal Methods

    /// <summary>그림자와 같은 지면 위치에 연출을 배치하기 위한 로컬 오프셋입니다.</summary>
    internal Vector2 Offset => _offset;

    /// <summary>그림자가 차지하는 로컬 가로 및 세로 길이입니다.</summary>
    internal Vector2 Size => _size;

    /// <summary>현재 반영 중인 부유 높이입니다.</summary>
    internal float CurrentElevation => _elevation;

    /// <summary>바닥이 없는 함정 등으로 인해 그림자가 강제 숨김 상태인지 여부입니다.</summary>
    internal bool IsForceHidden => _forceHidden;

    /// <summary>부모의 부유 높이에 맞춰 그림자를 바닥에 고정하고 크기·투명도·숨김을 반영합니다.</summary>
    /// <param name="elevation">부모가 바닥에서 떠 있는 높이입니다. 0 이상만 허용합니다.</param>
    /// <param name="forceHidden">구멍 위처럼 바닥이 없어 그림자를 숨겨야 하면 true입니다.</param>
    /// <param name="alphaScale">물웅덩이 등 지형별 추가 투명도 배율(0~1)입니다.</param>
    internal void SetElevation(float elevation, bool forceHidden = false, float alphaScale = 1f)
    {
        _elevation = Mathf.Max(0f, elevation);
        _forceHidden = forceHidden;
        _alphaScale = Mathf.Clamp01(alphaScale);
        if (_shadow) Sync();
    }

    /// <summary>프리팹이나 런타임 기본값으로 그림자 배치와 외형을 일괄 설정합니다.</summary>
    /// <param name="offset">부모 중심 기준 로컬 오프셋입니다.</param>
    /// <param name="size">그림자 타원의 가로·세로 크기입니다.</param>
    /// <param name="color">그림자 색상과 최대 불투명도입니다.</param>
    /// <param name="useFixedOrder">고정 sortingOrder를 사용할지 여부입니다.</param>
    /// <param name="fixedSortingOrder">고정 sortingOrder 값입니다.</param>
    internal void Configure(Vector2 offset, Vector2 size, Color color,
        bool useFixedOrder = false, int fixedSortingOrder = -1)
    {
        _offset = offset;
        _size = size;
        _color = color;
        _useFixedOrder = useFixedOrder;
        _fixedSortingOrder = fixedSortingOrder;
        if (_shadow) Sync();
    }

    #endregion

    #region Private Methods

    /// <summary>도메인 재로드 비활성 환경에서도 공유 텍스처 참조를 깨끗하게 초기화합니다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAsset()
    {
        _sharedSprite = null;
        _sharedTexture = null;
    }

    /// <summary>부모 렌더러를 확보하고 그림자 자식 SpriteRenderer를 한 번만 생성합니다.</summary>
    private void EnsureShadow()
    {
        if (!_parent) _parent = GetComponent<SpriteRenderer>();
        if (_shadow) return;

        var obj = new GameObject("Shadow");
        obj.layer = gameObject.layer;
        _shadowTransform = obj.transform;
        _shadowTransform.SetParent(transform, false);
        _shadow = obj.AddComponent<SpriteRenderer>();
        _shadow.sharedMaterial = _parent.sharedMaterial;
        _shadow.sprite = ResolveSprite();
    }

    /// <summary>부모 렌더러의 활성 상태, 투명도, 정렬 순서에 맞춰 그림자를 갱신합니다.</summary>
    private void Sync()
    {
        if (!_parent || !_shadow) return;
        if (_forceHidden)
        {
            _shadow.enabled = false;
            return;
        }

        float liftScale = Mathf.Clamp(1f - _elevation * _elevationScaleFactor, 0.35f, 1f);
        float liftAlpha = Mathf.Clamp(1f - _elevation * _elevationAlphaFactor, 0.15f, 1f) * _alphaScale;
        float alpha = _color.a * _parent.color.a * liftAlpha;
        bool visible = _parent.enabled && alpha > 0.001f;
        _shadow.enabled = visible;
        if (!visible) return;

        var sprite = ResolveSprite();
        if (_shadow.sprite != sprite) _shadow.sprite = sprite;
        _shadowTransform.localPosition = new Vector3(_offset.x, _offset.y - _elevation, 0f);
        _shadowTransform.localRotation = Quaternion.identity;
        var bounds = sprite.bounds.size;
        float sx = _size.x * liftScale / Mathf.Max(0.001f, bounds.x);
        float sy = _size.y * liftScale / Mathf.Max(0.001f, bounds.y);
        _shadowTransform.localScale = new Vector3(sx, sy, 1f);

        _shadow.color = new Color(_color.r, _color.g, _color.b, alpha);
        _shadow.sortingLayerID = _parent.sortingLayerID;
        _shadow.sortingOrder = _useFixedOrder ? _fixedSortingOrder : _parent.sortingOrder + _sortingOrderOffset;
    }

    /// <summary>커스텀 스프라이트가 없으면 부드러운 방사형 그라데이션 타원 스프라이트를 공유 반환합니다.</summary>
    private Sprite ResolveSprite()
    {
        if (_sprite) return _sprite;
        if (_sharedSprite) return _sharedSprite;

        _sharedTexture = new Texture2D(BlobTextureSize, BlobTextureSize, TextureFormat.RGBA32, false)
        {
            name = "ObjectShadowBlob",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        float center = (BlobTextureSize - 1) * 0.5f;
        float radius = center - 0.5f;
        var pixels = new Color32[BlobTextureSize * BlobTextureSize];
        for (int y = 0; y < BlobTextureSize; y++)
        for (int x = 0; x < BlobTextureSize; x++)
        {
            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
            float u = Mathf.InverseLerp(0.32f, 1f, dist);
            float falloff = 1f - u * u * (3f - 2f * u);
            byte a = (byte)Mathf.RoundToInt(falloff * 255f);
            pixels[y * BlobTextureSize + x] = new Color32(255, 255, 255, a);
        }
        _sharedTexture.SetPixels32(pixels);
        _sharedTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _sharedSprite = Sprite.Create(_sharedTexture,
            new Rect(0f, 0f, BlobTextureSize, BlobTextureSize),
            new Vector2(0.5f, 0.5f), BlobTextureSize);
        _sharedSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedSprite;
    }

    #endregion
}
