using UnityEngine;
using UnityEngine.UI;

/// <summary>현재 화면에 보이지 않는 목표(Goal)와 NPC의 방향을 회전 화살표 버튼 외곽 삼각형 테두리로 표시합니다.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayableCubemap))]
public sealed class AdjacentObjectDisplay : MonoBehaviour
{
    #region Constants and Types

    // 2배 슈퍼샘플링으로 대각선 삼각형 테두리를 선명하게 생성합니다.
    private const int Supersample = 2;
    // 인스펙터 버튼이 비어 있을 때 사용할 기본 화살표 크기(72×48)입니다.
    private static readonly Vector2 DefaultButtonSize = new(72f, 48f);

    /// <summary>한 방향 회전 버튼에 대응하는 단독·반반 분할 테두리 UI 이미지 묶음입니다.</summary>
    private sealed class DirectionBorder
    {
        internal readonly RectTransform Holder;
        internal readonly RectTransform ButtonRect;
        internal readonly Image ButtonImage;
        internal readonly Image GoalImage;
        internal readonly Image NpcImage;
        internal readonly Image SeamImage;

        internal DirectionBorder(RectTransform holder, RectTransform buttonRect, Image buttonImage,
            Image goalImage, Image npcImage, Image seamImage)
        {
            Holder = holder;
            ButtonRect = buttonRect;
            ButtonImage = buttonImage;
            GoalImage = goalImage;
            NpcImage = npcImage;
            SeamImage = seamImage;
        }
    }

    #endregion

    #region Constants and Fields

    [Header("테두리 설정")]
    [Tooltip("화살표 삼각형 바깥으로 감쌀 테두리 두께(UI px)입니다.")]
    [SerializeField, Range(4f, 24f)] private float _borderThickness = 11f;
    [Tooltip("테두리 바깥·안쪽 및 반반 분할 경계의 어두운 윤곽선 두께(UI px)입니다. 0이면 단색 테두리입니다.")]
    [SerializeField, Range(0f, 5f)] private float _outlineWidth = 2f;
    [Tooltip("직접 제작한 삼각형 테두리 스프라이트입니다. 비워 두면 화살표 비율에 맞춰 자동 생성합니다.")]
    [SerializeField] private Sprite _borderSprite;

    [Header("색상 및 투명도")]
    [Tooltip("목표 지점(Goal) 방향을 나타내는 테두리 색상입니다.")]
    [SerializeField] private Color _goalBorderColor = new(0.96f, 0.52f, 0.12f, 1f);
    [Tooltip("NPC 방향을 나타내는 테두리 색상입니다.")]
    [SerializeField] private Color _npcBorderColor = Color.white;
    [Tooltip("반반 분할 시 중앙 구분선 색상입니다.")]
    [SerializeField] private Color _outlineColor = new(0.08f, 0.08f, 0.10f, 1f);
    [Tooltip("대상이 현재 면의 정반대편 면(2회전 거리)에 있을 때 적용할 불투명도 비율입니다.")]
    [SerializeField, Range(0.15f, 1f)] private float _oppositeAlpha = 0.45f;

    // 4개 회전 버튼 뒤에 배치하는 테두리 전용 UI 루트입니다.
    private RectTransform _root;
    // CubeEdge(North, East, South, West) 순서로 관리하는 4방향 테두리 뷰입니다.
    private readonly DirectionBorder[] _borders = new DirectionBorder[4];
    // 런타임 생성 삼각형 테두리·구분선 텍스처와 스프라이트를 정리하기 위해 보관합니다.
    private Texture2D _generatedBorderTexture;
    private Sprite _generatedBorderSprite;
    private Texture2D _generatedSeamTexture;
    private Sprite _generatedSeamSprite;
    // 현재 생성된 텍스처의 기준 치수를 기억해 설정 변경 시에만 재생성합니다.
    private Vector2 _cachedButtonSize;
    private float _cachedThickness = -1f;
    private float _cachedOutline = -1f;
    // OnValidate에서는 Destroy를 호출하지 않고 다음 Update에서 안전하게 갱신합니다.
    private bool _needsRebuild;
    // 표시 대상과 회전 버튼 참조를 가져오는 맵과 프리뷰 컨트롤러입니다.
    private PlayableCubemap _map;
    private CubePreviewController _preview;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>회전 화살표 버튼과 같은 Canvas 부모에 4방향 테두리 UI를 한 번 생성합니다.</summary>
    private void Awake()
    {
        _map = GetComponent<PlayableCubemap>();
        _preview = GetComponent<CubePreviewController>();
        BuildOverlays();
    }

    /// <summary>먼저 확정된 보드도 표시할 수 있도록 구독 직후 현재 결과를 읽습니다.</summary>
    private void OnEnable()
    {
        if (!_root) BuildOverlays();
        _map.AdjacentObjects.Changed += Refresh;
        Refresh();
    }

    /// <summary>비활성 상태에서는 갱신을 중단하고 모든 테두리를 숨깁니다.</summary>
    private void OnDisable()
    {
        if (_map) _map.AdjacentObjects.Changed -= Refresh;
        if (_root) _root.gameObject.SetActive(false);
    }

    /// <summary>플레이 중 인스펙터 값이 바뀌면 다음 프레임에 테두리 텍스처와 색상을 안전하게 갱신합니다.</summary>
    private void Update()
    {
        if (!_needsRebuild) return;
        _needsRebuild = false;
        Refresh();
    }

    /// <summary>플레이 중 인스펙터 변경을 표시 갱신 예약으로 전달합니다.</summary>
    private void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled) _needsRebuild = true;
    }

    /// <summary>컴포넌트 제거 시 UI 루트와 런타임 생성 텍스처·스프라이트를 모두 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_root) Destroy(_root.gameObject);
        ReleaseGeneratedSprites();
    }

    #endregion

    #region Private Methods

    /// <summary>관찰 결과 변경 또는 인스펙터 적용 요청에 맞춰 4방향 화살표 테두리를 갱신합니다.</summary>
    [ContextMenu("화살표 테두리 설정 적용")]
    private void Refresh()
    {
        if (!_root || !isActiveAndEnabled || !_map) return;
        var observer = _map.AdjacentObjects;
        if (!observer.HasSnapshot)
        {
            _root.gameObject.SetActive(false);
            return;
        }

        var snapshot = observer.Current;
        bool anyVisible = snapshot.Goal.Visible || snapshot.Npc.Visible;
        _root.gameObject.SetActive(anyVisible);
        if (!anyVisible) return;

        EnsureSprites();
        for (int side = 0; side < 4; side++)
        {
            var border = _borders[side];
            if (border == null) continue;
            var edge = (CubeEdge)side;
            bool hasGoal = snapshot.Goal.Visible && snapshot.Goal.Direction == edge;
            bool hasNpc = snapshot.Npc.Visible && snapshot.Npc.Direction == edge;
            ApplyDirection(border, hasGoal, snapshot.Goal.IsOpposite, hasNpc, snapshot.Npc.IsOpposite);
        }
    }

    /// <summary>회전 버튼 4개에 맞춰 테두리 UI 루트와 각 방향별 오버레이 이미지를 생성합니다.</summary>
    private void BuildOverlays()
    {
        if (!_preview || _root) return;
        RectTransform parent = null;
        var buttonRects = new RectTransform[4];
        for (int side = 0; side < 4; side++)
        {
            var button = _preview.GetRotationButton((CubeEdge)side);
            if (!button) continue;
            var rect = button.GetComponent<RectTransform>();
            buttonRects[side] = rect;
            if (!parent && rect.parent is RectTransform rt) parent = rt;
        }
        if (!parent) return;

        var rootObj = new GameObject("RotationButtonBorderRoot", typeof(RectTransform));
        rootObj.layer = parent.gameObject.layer;
        _root = rootObj.GetComponent<RectTransform>();
        _root.SetParent(parent, false);
        _root.anchorMin = Vector2.zero;
        _root.anchorMax = Vector2.one;
        _root.offsetMin = Vector2.zero;
        _root.offsetMax = Vector2.zero;
        // 회전 버튼들보다 먼저 그려져 버튼 삼각형 바깥쪽을 감쌉니다.
        _root.SetSiblingIndex(0);

        for (int side = 0; side < 4; side++)
        {
            var buttonRect = buttonRects[side];
            if (!buttonRect) continue;
            var buttonImage = buttonRect.GetComponent<Image>();
            var holderObj = new GameObject($"{(CubeEdge)side}Border", typeof(RectTransform));
            holderObj.layer = parent.gameObject.layer;
            var holder = holderObj.GetComponent<RectTransform>();
            holder.SetParent(_root, false);

            var goalImage = CreateOverlayImage("GoalBorder", holder, Image.OriginHorizontal.Left);
            var npcImage = CreateOverlayImage("NpcBorder", holder, Image.OriginHorizontal.Right);
            var seamImage = CreateOverlayImage("SplitSeam", holder, Image.OriginHorizontal.Left);
            seamImage.type = Image.Type.Simple;

            holder.gameObject.SetActive(false);
            _borders[side] = new DirectionBorder(holder, buttonRect, buttonImage, goalImage, npcImage, seamImage);
            if (_cachedButtonSize == Vector2.zero)
                _cachedButtonSize = GetDrawnTriangleRect(buttonRect, buttonImage).Size;
        }
        if (_cachedButtonSize == Vector2.zero) _cachedButtonSize = DefaultButtonSize;
        _root.gameObject.SetActive(false);
    }

    /// <summary>클릭을 방해하지 않는 채우기형 테두리 이미지를 하나 생성합니다.</summary>
    private static Image CreateOverlayImage(string name, RectTransform parent, Image.OriginHorizontal origin)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.layer = parent.gameObject.layer;
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = obj.GetComponent<Image>();
        image.raycastTarget = false;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)origin;
        image.fillAmount = 1f;
        image.enabled = false;
        return image;
    }

    /// <summary>단일 방향 버튼에 대해 단독 전체 테두리 또는 Goal·NPC 반반 분할 테두리를 반영합니다.</summary>
    private void ApplyDirection(DirectionBorder border, bool hasGoal, bool goalOpposite, bool hasNpc, bool npcOpposite)
    {
        bool visible = hasGoal || hasNpc;
        border.Holder.gameObject.SetActive(visible);
        if (!visible) return;

        SyncHolderTransform(border);
        var sprite = _borderSprite ? _borderSprite : _generatedBorderSprite;
        bool split = hasGoal && hasNpc;

        float goalAlpha = goalOpposite ? _oppositeAlpha : 1f;
        float npcAlpha = npcOpposite ? _oppositeAlpha : 1f;

        ApplyHalf(border.GoalImage, sprite, hasGoal, split, _goalBorderColor, goalAlpha);
        ApplyHalf(border.NpcImage, sprite, hasNpc, split, _npcBorderColor, npcAlpha);

        bool showSeam = split && !_borderSprite && _outlineWidth > 0f && _generatedSeamSprite;
        border.SeamImage.enabled = showSeam;
        if (showSeam)
        {
            border.SeamImage.sprite = _generatedSeamSprite;
            var seamColor = _outlineColor;
            seamColor.a *= Mathf.Max(goalAlpha, npcAlpha);
            border.SeamImage.color = seamColor;
        }
    }

    /// <summary>Goal 또는 NPC 테두리 이미지의 채움 비율(전체 1.0 또는 절반 0.5)과 색상을 적용합니다.</summary>
    private static void ApplyHalf(Image image, Sprite sprite, bool active, bool split, Color baseColor, float alpha)
    {
        image.enabled = active;
        if (!active) return;
        image.sprite = sprite;
        image.fillAmount = split ? 0.5f : 1f;
        baseColor.a *= alpha;
        image.color = baseColor;
    }

    /// <summary>버튼의 실제 삼각형 영역(스프라이트 투명 여백 제외)·위치·회전에 맞춰 테두리 홀더를 밀착 정렬합니다.</summary>
    private void SyncHolderTransform(DirectionBorder border)
    {
        var buttonRect = border.ButtonRect;
        var (drawnSize, drawnOffset) = GetDrawnTriangleRect(buttonRect, border.ButtonImage);
        float w = drawnSize.x;
        float h = drawnSize.y;
        float t = _borderThickness;
        var (extX, extTop) = TriangleExtensions(w, h, t);

        border.Holder.anchorMin = buttonRect.anchorMin;
        border.Holder.anchorMax = buttonRect.anchorMax;
        border.Holder.pivot = new Vector2(0.5f, 0.5f);
        border.Holder.localRotation = buttonRect.localRotation;
        border.Holder.localScale = buttonRect.localScale;
        // 스프라이트 내부 투명 여백 오프셋과 꼭짓점·밑변 확장 차이를 함께 보정합니다.
        var localOffset = new Vector3(drawnOffset.x, drawnOffset.y + (extTop - t) * 0.5f, 0f);
        border.Holder.anchoredPosition = buttonRect.anchoredPosition +
            (Vector2)(buttonRect.localRotation * localOffset);
        border.Holder.sizeDelta = new Vector2(w + 2f * extX, h + t + extTop);
    }

    /// <summary>버튼 Image 스프라이트의 투명 여백을 제외한 실제 삼각형 크기와 버튼 중심 기준 오프셋을 구합니다.</summary>
    private static (Vector2 Size, Vector2 Offset) GetDrawnTriangleRect(RectTransform buttonRect, Image buttonImage)
    {
        var rectSize = buttonRect ? buttonRect.sizeDelta : DefaultButtonSize;
        float w = Mathf.Max(1f, rectSize.x);
        float h = Mathf.Max(1f, rectSize.y);
        var sprite = buttonImage ? buttonImage.sprite : null;
        if (!sprite || sprite.rect.width <= 0f || sprite.rect.height <= 0f)
            return (new Vector2(w, h), Vector2.zero);

        var pad = UnityEngine.Sprites.DataUtility.GetPadding(sprite);
        float padL = pad.x / sprite.rect.width * w;
        float padB = pad.y / sprite.rect.height * h;
        float padR = pad.z / sprite.rect.width * w;
        float padT = pad.w / sprite.rect.height * h;
        float drawnW = Mathf.Max(1f, w - padL - padR);
        float drawnH = Mathf.Max(1f, h - padB - padT);
        var offset = new Vector2((padL - padR) * 0.5f, (padB - padT) * 0.5f);
        return (new Vector2(drawnW, drawnH), offset);
    }

    /// <summary>이등변 삼각형의 세 변을 바깥쪽으로 두께 t만큼 균일 확장할 때 가로·상단 확장량을 구합니다.</summary>
    private static (float ExtX, float ExtTop) TriangleExtensions(float width, float height, float thickness)
    {
        float halfW = width * 0.5f;
        float leg = Mathf.Sqrt(halfW * halfW + height * height);
        // 빗변 단위 외향 법선 (nx, ny) = (height / leg, halfW / leg)
        float nx = height / leg;
        float ny = halfW / leg;
        float extX = thickness * (1f + ny) / nx;
        float extTop = thickness / nx;
        return (extX, extTop);
    }

    /// <summary>테두리 두께나 윤곽선 두께가 바뀐 경우에만 중공 삼각형 테두리 스프라이트를 재생성합니다.</summary>
    private void EnsureSprites()
    {
        if (_borderSprite) return;
        Vector2 size = _cachedButtonSize == Vector2.zero ? DefaultButtonSize : _cachedButtonSize;
        if (_generatedBorderSprite &&
            Mathf.Approximately(_cachedThickness, _borderThickness) &&
            Mathf.Approximately(_cachedOutline, _outlineWidth))
            return;

        ReleaseGeneratedSprites();
        _cachedThickness = _borderThickness;
        _cachedOutline = _outlineWidth;

        float w = Mathf.Max(1f, size.x);
        float h = Mathf.Max(1f, size.y);
        float t = _borderThickness;
        float o = _outlineWidth;
        var (extX, extTop) = TriangleExtensions(w, h, t);
        float totalW = w + 2f * extX;
        float totalH = h + t + extTop;

        int texW = Mathf.Max(8, Mathf.CeilToInt(totalW * Supersample));
        int texH = Mathf.Max(8, Mathf.CeilToInt(totalH * Supersample));

        // 버튼 내부 삼각형 꼭짓점 (A: 좌하, B: 우하, C: 상단)
        float ax = extX, ay = t;
        float bx = extX + w, by = t;
        float halfW = w * 0.5f;
        float leg = Mathf.Sqrt(halfW * halfW + h * h);
        float nx = h / leg;
        float ny = halfW / leg;
        float centerX = totalW * 0.5f;

        var borderPixels = new Color32[texW * texH];
        var seamPixels = new Color32[texW * texH];
        const byte outlineLum = 22;

        for (int py = 0; py < texH; py++)
        {
            float y = (py + 0.5f) / texH * totalH;
            float dBottom = ay - y;
            for (int px = 0; px < texW; px++)
            {
                float x = (px + 0.5f) / texW * totalW;
                float dLeft = -nx * (x - ax) + ny * (y - ay);
                float dRight = nx * (x - bx) + ny * (y - by);
                // 세 변의 외향 부호 거리 최댓값이 정확히 뾰족한 삼각형 오프셋 등고선을 만듭니다.
                float d = Mathf.Max(dBottom, Mathf.Max(dLeft, dRight));

                float outerCov = 1f - SmoothStep(t - 0.65f, t + 0.35f, d);
                // 버튼 가장자리와 미세한 틈이 생기지 않도록 안쪽으로 0.5px 겹칩니다.
                float innerCov = SmoothStep(-1.0f, 0.0f, d);
                float alpha = outerCov * innerCov;
                int idx = py * texW + px;
                if (alpha <= 0.001f) continue;

                byte lum = 255;
                if (o > 0f)
                {
                    float outFill = 1f - SmoothStep(t - o - 0.45f, t - o + 0.45f, d);
                    float inFill = SmoothStep(o - 0.45f, o + 0.45f, d);
                    float fill = outFill * inFill;
                    lum = (byte)Mathf.RoundToInt(Mathf.Lerp(outlineLum, 255f, fill));

                    float seamCov = 1f - SmoothStep(o * 0.5f - 0.45f, o * 0.5f + 0.45f, Mathf.Abs(x - centerX));
                    float seamAlpha = alpha * seamCov;
                    if (seamAlpha > 0.001f)
                        seamPixels[idx] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(seamAlpha * 255f));
                }
                borderPixels[idx] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        _generatedBorderTexture = CreateTexture("RotationTriangleBorder", texW, texH, borderPixels);
        _generatedBorderSprite = Sprite.Create(_generatedBorderTexture,
            new Rect(0f, 0f, texW, texH), new Vector2(0.5f, 0.5f), 100f);

        _generatedSeamTexture = CreateTexture("RotationTriangleSeam", texW, texH, seamPixels);
        _generatedSeamSprite = Sprite.Create(_generatedSeamTexture,
            new Rect(0f, 0f, texW, texH), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>경계 구간 [edge0, edge1]에서 x를 0~1로 부드럽게 보간합니다.</summary>
    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float u = Mathf.InverseLerp(edge0, edge1, x);
        return u * u * (3f - 2f * u);
    }

    /// <summary>필터링과 클램프 설정이 적용된 UI용 RGBA32 텍스처를 생성합니다.</summary>
    private static Texture2D CreateTexture(string name, int width, int height, Color32[] pixels)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(pixels);
        tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return tex;
    }

    /// <summary>런타임에 생성한 테두리 및 구분선 텍스처와 스프라이트를 해제합니다.</summary>
    private void ReleaseGeneratedSprites()
    {
        if (_generatedBorderSprite) Destroy(_generatedBorderSprite);
        if (_generatedBorderTexture) Destroy(_generatedBorderTexture);
        if (_generatedSeamSprite) Destroy(_generatedSeamSprite);
        if (_generatedSeamTexture) Destroy(_generatedSeamTexture);
        _generatedBorderSprite = null;
        _generatedBorderTexture = null;
        _generatedSeamSprite = null;
        _generatedSeamTexture = null;
    }

    #endregion
}
