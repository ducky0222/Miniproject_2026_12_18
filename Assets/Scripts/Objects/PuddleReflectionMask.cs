using UnityEngine;

/// <summary>물웅덩이 타일 내부 영역에만 수면 반사와 파문이 그려지도록 공유 둥근 사각 SpriteMask를 관리합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class PuddleReflectionMask : MonoBehaviour
{
    #region Constants and Fields

    // 물웅덩이 테두리 흰 물결선 안쪽만 덮는 공유 마스크 텍스처 해상도입니다.
    private const int MaskTextureSize = 64;
    // 도메인 재로드 없이 재실행할 때도 안전하게 공유 마스크 스프라이트를 관리합니다.
    private static Texture2D _sharedTexture;
    private static Sprite _sharedSprite;

    [Header("마스크 영역")]
    [Tooltip("타일 외곽에서 안쪽으로 들여쓸 여백 비율입니다. 값이 클수록 물 테두리 안쪽으로 좁아집니다.")]
    [SerializeField, Range(0f, 0.25f)] private float _inset = 0.065f;
    [Tooltip("둥근 모서리 반경 비율입니다.")]
    [SerializeField, Range(0.05f, 0.45f)] private float _cornerRadius = 0.17f;

    // 가시성과 투명도를 추적할 물웅덩이 렌더러입니다.
    private SpriteRenderer _renderer;
    // Puddle_Fade 등 퇴장 연출 시작 시 마스크를 즉시 끄기 위한 비주얼 컴포넌트입니다.
    private MapObjectVisual _visual;
    // 런타임에 한 번 생성해 풀 재사용 시 함께 유지하는 마스크 자식 컴포넌트입니다.
    private SpriteMask _mask;

    #endregion

    #region Public Properties

    /// <summary>현재 물웅덩이 반사 마스크가 활성화되어 있으면 true입니다.</summary>
    internal bool IsMaskActive => _mask && _mask.enabled;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>부모 렌더러를 캐싱하고 공유 둥근 사각 SpriteMask 자식을 한 번 생성합니다.</summary>
    private void Awake() => EnsureMask();

    /// <summary>풀 대여 또는 면 활성화 직후 첫 프레임부터 마스크 상태를 동기화합니다.</summary>
    private void OnEnable()
    {
        EnsureMask();
        Sync();
    }

    /// <summary>비활성화 또는 풀 반환 시 마스크를 즉시 꺼서 잔상을 남기지 않습니다.</summary>
    private void OnDisable()
    {
        if (_mask) _mask.enabled = false;
    }

    /// <summary>소멸 연출과 면 전환 투명도에 맞춰 매 프레임 마스크 활성 상태를 갱신합니다.</summary>
    private void LateUpdate() => Sync();

    /// <summary>런타임에 생성한 마스크 자식 오브젝트만 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_mask) Destroy(_mask.gameObject);
    }

    #endregion

    #region Internal Methods

    /// <summary>풀 반환 시 즉시 마스크를 비활성화합니다.</summary>
    internal void DisableMask()
    {
        if (_mask) _mask.enabled = false;
    }

    #endregion

    #region Private Methods

    /// <summary>도메인 재로드 비활성 환경에서도 공유 마스크 텍스처 참조를 초기화합니다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAsset()
    {
        _sharedSprite = null;
        _sharedTexture = null;
    }

    /// <summary>부모 컴포넌트를 확보하고 자식 SpriteMask를 한 번만 생성합니다.</summary>
    private void EnsureMask()
    {
        if (!_renderer) _renderer = GetComponent<SpriteRenderer>();
        if (!_visual) _visual = GetComponent<MapObjectVisual>();
        if (_mask) return;

        var obj = new GameObject("WaterMask");
        obj.layer = gameObject.layer;
        var t = obj.transform;
        t.SetParent(transform, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;

        _mask = obj.AddComponent<SpriteMask>();
        _mask.sprite = ResolveSprite();
        _mask.alphaCutoff = 0.5f;
        _mask.isCustomRangeActive = false;
    }

    /// <summary>물웅덩이 렌더러가 보이고 퇴장 중이 아닐 때만 마스크를 켭니다.</summary>
    private void Sync()
    {
        if (!_renderer || !_mask) return;
        bool exiting = _visual && _visual.IsExiting;
        bool visible = _renderer.enabled && _renderer.color.a > 0.25f && !exiting;
        _mask.enabled = visible;
    }

    /// <summary>물웅덩이 안쪽 모양에 맞춘 둥근 사각 마스크 스프라이트를 1회 생성해 공유합니다.</summary>
    /// <returns>1×1 월드 유닛 크기의 둥근 사각 마스크 스프라이트입니다.</returns>
    private Sprite ResolveSprite()
    {
        if (_sharedSprite) return _sharedSprite;

        _sharedTexture = new Texture2D(MaskTextureSize, MaskTextureSize, TextureFormat.RGBA32, false)
        {
            name = "PuddleReflectionMaskTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float halfExtent = 0.5f - _inset;
        float radius = Mathf.Min(_cornerRadius, halfExtent);
        float inner = halfExtent - radius;
        var pixels = new Color32[MaskTextureSize * MaskTextureSize];
        for (int y = 0; y < MaskTextureSize; y++)
        for (int x = 0; x < MaskTextureSize; x++)
        {
            float u = (x + 0.5f) / MaskTextureSize - 0.5f;
            float v = (y + 0.5f) / MaskTextureSize - 0.5f;
            float qx = Mathf.Max(Mathf.Abs(u) - inner, 0f);
            float qy = Mathf.Max(Mathf.Abs(v) - inner, 0f);
            float dist = Mathf.Sqrt(qx * qx + qy * qy) - radius;
            byte a = dist <= 0f ? (byte)255 : (byte)0;
            pixels[y * MaskTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedTexture.SetPixels32(pixels);
        _sharedTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _sharedSprite = Sprite.Create(_sharedTexture,
            new Rect(0f, 0f, MaskTextureSize, MaskTextureSize),
            new Vector2(0.5f, 0.5f), MaskTextureSize);
        _sharedSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedSprite;
    }

    #endregion
}
