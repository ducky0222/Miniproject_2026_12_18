using UnityEngine;

/// <summary>못 미는 오브젝트에 부딪혔을 때 해당 타일 강조와 가상 마우스 커서 호버 시범 연출을 표시합니다.</summary>
[DisallowMultipleComponent]
public sealed class TutorialWallHoverGuide : MonoBehaviour
{
    #region Constants and Fields

    // 1회 생성해 공유하는 프로시저럴 포인터 커서, 호버 링, 타일 테두리 스프라이트입니다.
    private static Sprite _sharedCursorSprite;
    private static Sprite _sharedRingSprite;
    private static Sprite _sharedFrameSprite;

    [Header("커서 및 강조 설정")]
    [Tooltip("비워 두면 기본 흰색 포인터 커서를 자동 생성합니다. 커스텀 커서 스프라이트를 연결할 수 있습니다.")]
    [SerializeField] private Sprite _cursorSprite;
    [Tooltip("가상 마우스 커서의 크기(타일 단위)입니다.")]
    [SerializeField, Range(0.3f, 1.2f)] private float _cursorSize = 0.58f;
    [Tooltip("커서가 접근하기 시작하는 대상 타일 기준 오프셋(타일 단위)입니다.")]
    [SerializeField] private Vector2 _approachOffset = new(0.65f, -0.65f);
    [Tooltip("대상 타일 테두리와 호버 링 강조 색상입니다.")]
    [SerializeField] private Color _accentColor = new(1f, 0.88f, 0.34f, 0.92f);
    [Tooltip("호버 시범 1주기 총 시간(초)입니다. 이동 0.5초 + 1초 머무름 + 퇴장 구간을 포함합니다.")]
    [SerializeField, Min(1.2f)] private float _cycleSeconds = 2.15f;
    [Tooltip("호버 힌트 표시 완료 후 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.25f;

    // 월드 공간에 배치하는 가이드 루트와 3개 레이어입니다.
    private Transform _root;
    private SpriteRenderer _frameRenderer;
    private SpriteRenderer _ringRenderer;
    private SpriteRenderer _cursorRenderer;
    // 시범 경과 시간과 완료 퇴장 경과 시간입니다.
    private float _elapsed;
    private float _exit;

    #endregion

    #region Public Properties

    /// <summary>벽/오브젝트 호버 안내가 현재 화면에 표시 중이면 true입니다.</summary>
    internal bool IsShowing => _root && _root.gameObject.activeSelf;

    #endregion

    #region Internal Methods

    /// <summary>대상 타일 위치에 강조 테두리와 가상 커서 호버 시범을 갱신합니다.</summary>
    /// <param name="worldPosition">강조할 대상 타일의 현재 화면 월드 좌표입니다.</param>
    /// <param name="userHoveringTarget">사용자의 실제 마우스가 대상 타일 위에 올라와 있으면 true입니다.</param>
    /// <param name="exiting">실제 호버 힌트가 표시되어 퇴장 연출 중이면 true입니다.</param>
    /// <returns>퇴장 연출이 완전히 끝나면 true입니다.</returns>
    internal bool Tick(Vector3 worldPosition, bool userHoveringTarget, bool exiting)
    {
        EnsureVisuals();
        if (!_root.gameObject.activeSelf)
            _root.gameObject.SetActive(true);

        _root.position = worldPosition;

        float dt = Time.deltaTime;
        _elapsed += dt;
        if (exiting) _exit += dt;

        float exitFade = exiting ? Mathf.SmoothStep(0f, 1f, _exit / _fadeSeconds) : 0f;
        float overallAlpha = 1f - exitFade;

        // 1. 대상 타일 테두리 반짝임
        float frameWave = 0.5f - 0.5f * Mathf.Cos(_elapsed * 5.2f);
        _frameRenderer.transform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.09f, frameWave);
        _frameRenderer.color = new Color(
            _accentColor.r, _accentColor.g, _accentColor.b,
            _accentColor.a * (0.45f + 0.55f * frameWave) * overallAlpha);

        // 2. 가상 커서 접근(0~0.5초) -> 1초 머무름(0.5~1.55초) -> 페이드아웃(1.55~1.95초) -> 짧은 휴식
        float cycle = _elapsed % _cycleSeconds;
        float moveEnd = 0.5f;
        float holdEnd = 1.55f;
        float fadeOutEnd = 1.95f;

        float cursorAlpha;
        Vector2 cursorOffset;
        float ringProgress = 0f;

        if (cycle < moveEnd)
        {
            float t = Mathf.SmoothStep(0f, 1f, cycle / moveEnd);
            cursorOffset = Vector2.Lerp(_approachOffset, Vector2.zero, t);
            cursorAlpha = Mathf.SmoothStep(0f, 1f, cycle / 0.2f);
        }
        else if (cycle < holdEnd)
        {
            cursorOffset = Vector2.zero;
            cursorAlpha = 1f;
            ringProgress = Mathf.Clamp01((cycle - moveEnd) / (holdEnd - moveEnd));
        }
        else if (cycle < fadeOutEnd)
        {
            float t = Mathf.SmoothStep(0f, 1f, (cycle - holdEnd) / (fadeOutEnd - holdEnd));
            cursorOffset = Vector2.Lerp(Vector2.zero, _approachOffset * 0.25f, t);
            cursorAlpha = 1f - t;
            ringProgress = 1f;
        }
        else
        {
            cursorOffset = _approachOffset;
            cursorAlpha = 0f;
        }

        // 사용자가 실제 마우스를 대상 칸에 올리면 가상 커서를 연하게 비켜주어 겹침을 방지합니다.
        float userDim = userHoveringTarget ? 0.2f : 1f;
        float finalCursorAlpha = cursorAlpha * overallAlpha * userDim;

        _cursorRenderer.transform.localPosition = new Vector3(cursorOffset.x, cursorOffset.y, 0f);
        _cursorRenderer.transform.localScale = Vector3.one * (_cursorSize * (1f - exitFade * 0.2f));
        _cursorRenderer.color = new Color(1f, 1f, 1f, finalCursorAlpha);

        // 3. 1초 머무름 중 커서 주변 원형 호버 링 연출
        float ringAlpha = ringProgress > 0f && cycle < fadeOutEnd
            ? Mathf.Sin(ringProgress * Mathf.PI) * 0.9f * overallAlpha * userDim
            : 0f;
        float ringScale = Mathf.Lerp(0.28f, 0.72f, ringProgress);
        _ringRenderer.transform.localScale = Vector3.one * ringScale;
        _ringRenderer.color = new Color(_accentColor.r, _accentColor.g, _accentColor.b, ringAlpha);

        if (exiting && exitFade >= 1f)
        {
            Hide();
            return true;
        }
        return false;
    }

    /// <summary>강조 테두리와 가상 커서를 화면에서 숨깁니다.</summary>
    internal void Hide()
    {
        if (_root) _root.gameObject.SetActive(false);
    }

    /// <summary>새 배치나 재시작 시 진행 시간과 표시 상태를 초기화합니다.</summary>
    internal void ResetVisuals()
    {
        Hide();
        _elapsed = _exit = 0f;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>비활성화 중에는 표시를 숨깁니다.</summary>
    private void OnDisable() => Hide();

    /// <summary>동적으로 생성한 월드 가이드 오브젝트를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_root) Destroy(_root.gameObject);
    }

    #endregion

    #region Private Methods

    /// <summary>대상 타일 강조 테두리, 호버 링과 가상 마우스 커서를 1회 생성합니다.</summary>
    private void EnsureVisuals()
    {
        if (_root) return;

        EnsureSharedSprites();

        var rootGo = new GameObject("TutorialWallHoverGuide");
        _root = rootGo.transform;
        _root.SetParent(transform, false);

        _frameRenderer = CreateLayer(_root, "TileHighlight", _sharedFrameSprite, sortingOrder: 12);
        _ringRenderer = CreateLayer(_root, "HoverRing", _sharedRingSprite, sortingOrder: 13);
        _cursorRenderer = CreateLayer(_root, "VirtualCursor", _cursorSprite ? _cursorSprite : _sharedCursorSprite, sortingOrder: 14);

        rootGo.SetActive(false);
    }

    /// <summary>지정한 스프라이트와 정렬 순서로 자식 SpriteRenderer 레이어를 생성합니다.</summary>
    private static SpriteRenderer CreateLayer(Transform parent, string objectName, Sprite sprite, int sortingOrder)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    /// <summary>외부 이미지 없이 선명한 포인터 커서, 원형 링, 사각 테두리 스프라이트를 1회 생성합니다.</summary>
    private static void EnsureSharedSprites()
    {
        if (!_sharedFrameSprite) _sharedFrameSprite = BuildFrameSprite(64);
        if (!_sharedRingSprite) _sharedRingSprite = BuildRingSprite(96);
        if (!_sharedCursorSprite) _sharedCursorSprite = BuildCursorSprite(64);
    }

    /// <summary>타일 외곽을 부드럽게 감싸는 둥근 테두리 스프라이트를 생성합니다.</summary>
    private static Sprite BuildFrameSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TutorialHoverFrame",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        float outer = half - 2f;
        float inner = half - 8f;
        float radius = 10f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = Mathf.Abs(x + 0.5f - half);
                float py = Mathf.Abs(y + 0.5f - half);
                float dx = Mathf.Max(px - (outer - radius), 0f);
                float dy = Mathf.Max(py - (outer - radius), 0f);
                float dOuter = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                float ix = Mathf.Max(px - (inner - radius * 0.6f), 0f);
                float iy = Mathf.Max(py - (inner - radius * 0.6f), 0f);
                float dInner = Mathf.Sqrt(ix * ix + iy * iy) - radius * 0.6f;

                float a = Mathf.Clamp01(1f - dOuter) * Mathf.Clamp01(dInner + 1f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>1초 호버 머무름을 표현하는 부드러운 원형 링 스프라이트를 생성합니다.</summary>
    private static Sprite BuildRingSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TutorialHoverRing",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            float dy = (y + 0.5f - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = 1f - Mathf.Clamp01(Mathf.Abs(dist - 0.78f) / 0.14f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(ring * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>화살표 꼭짓점이 피벗에 맞춰진 흰색+짙은 외곽선 마우스 포인터 스프라이트를 생성합니다.</summary>
    private static Sprite BuildCursorSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TutorialVirtualCursor",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        // 정규화 좌표(0~1, 원점 좌하단): 꼭짓점(0.14, 0.90)에서 우하단으로 뻗는 클래식 화살표 포인터
        Vector2[] poly =
        {
            new(0.14f, 0.90f),
            new(0.14f, 0.22f),
            new(0.32f, 0.39f),
            new(0.45f, 0.10f),
            new(0.57f, 0.15f),
            new(0.44f, 0.44f),
            new(0.68f, 0.45f)
        };

        var pixels = new Color32[size * size];
        var white = new Color32(255, 255, 255, 255);
        var outline = new Color32(32, 30, 52, 255);
        var clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size;
                var p = new Vector2(nx, ny);
                bool inside = PointInPolygon(p, poly);
                float edgeDist = DistanceToPolygonEdges(p, poly);

                if (inside)
                    pixels[y * size + x] = edgeDist < 0.045f ? outline : white;
                else if (edgeDist < 0.032f)
                    pixels[y * size + x] = outline;
                else
                    pixels[y * size + x] = clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        // 화살표 끝(0.14, 0.90)을 피벗으로 지정해 로컬 (0,0)이 정확히 타일 중앙을 가리킵니다.
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.14f, 0.90f), size);
    }

    private static bool PointInPolygon(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    private static float DistanceToPolygonEdges(Vector2 p, Vector2[] poly)
    {
        float min = float.MaxValue;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j];
            Vector2 b = poly[i];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.00001f, ab.sqrMagnitude));
            float d = Vector2.Distance(p, a + ab * t);
            if (d < min) min = d;
        }
        return min;
    }

    #endregion
}
