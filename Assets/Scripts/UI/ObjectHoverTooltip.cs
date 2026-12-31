using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>맵 배치 단계에서 플레이어를 제외한 오브젝트 위에 커서를 올리면 분류 색상 강조 호버 힌트를 표시합니다.</summary>
[DisallowMultipleComponent]
public sealed class ObjectHoverTooltip : MonoBehaviour
{
    #region Constants and Fields

    // 둥근 모서리 9-슬라이스 카드 배경 텍스처 크기와 여백입니다.
    private const int CardTextureSize = 32;
    private const int CardCornerRadius = 7;

    // 1회 생성해 공유하는 9-슬라이스 둥근 카드 스프라이트입니다.
    private static Texture2D _sharedCardTexture;
    private static Sprite _sharedCardSprite;

    // 본문 내 오브젝트 명칭과 분류 키워드(장애물·함정·원소)를 오탐 없이 한 번에 치환하는 정규식입니다.
    private static readonly Regex KeywordRegex = new(
        "불가|물결|물음표|물체|불필요|물웅덩이|불구덩이|바위가시|도착 지점|도착지점|일반 벽|일반벽|장애물|함정|원소|NPC|구멍|가시|얼음|나무|바위|바람|(?<![가-힣])(?:불|물|흙|풀)",
        RegexOptions.Compiled);

    [Header("연결 참조")]
    [Tooltip("호버 대상을 조회할 PlayableCubemap입니다. 비워 두면 씬에서 자동 탐색합니다.")]
    [SerializeField] private PlayableCubemap _map;
    [Tooltip("비워 두면 Utility의 메인 카메라를 우선 사용합니다.")]
    [SerializeField] private Camera _camera;

    [Header("호버 동작")]
    [Tooltip("같은 오브젝트 위에 커서를 올려 둔 뒤 힌트가 나타나기까지의 대기 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float _hoverDelay = 1.0f;
    [Tooltip("힌트가 서서히 나타나는 페이드인 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _fadeDuration = 0.14f;
    [Tooltip("커서 위치에서 툴팁 카드를 띄울 화면 픽셀 오프셋입니다.")]
    [SerializeField] private Vector2 _cursorOffset = new(24f, -24f);
    [Tooltip("툴팁이 화면 가장자리에서 유지할 최소 여백(픽셀)입니다.")]
    [SerializeField, Min(0f)] private float _screenMargin = 18f;
    [Tooltip("툴팁 카드의 최대 가로 폭(픽셀)입니다.")]
    [SerializeField, Min(180f)] private float _maxWidth = 460f;

    [Header("카드 스타일")]
    [Tooltip("툴팁 제목과 본문에 사용할 TMP 폰트 에셋입니다. 지정하면 TextMeshProUGUI로 생성하고 비워 두면 Legacy Text를 사용합니다.")]
    [SerializeField] private TMP_FontAsset _fontAsset;
    [Tooltip("툴팁 배경 색상입니다. 하얀색 NPC와 모든 분류 색상이 부드럽고 선명하게 읽히는 딥톤을 권장합니다.")]
    [SerializeField] private Color _panelColor = new(0.118f, 0.184f, 0.165f, 0.95f);
    [Tooltip("툴팁 외곽 테두리 색상입니다.")]
    [SerializeField] private Color _borderColor = new(0.92f, 0.96f, 0.94f, 0.28f);
    [Tooltip("설명 본문의 기본 글자 색상입니다. 순백보다 한 톤 낮춰 하얀색 NPC 이름과 조화됩니다.")]
    [SerializeField] private Color _bodyTextColor = new(0.84f, 0.89f, 0.86f, 1.0f);
    [Tooltip("이름 글자 크기(px)입니다.")]
    [SerializeField, Min(12)] private int _titleFontSize = 25;
    [Tooltip("설명 본문 글자 크기(px)입니다.")]
    [SerializeField, Min(10)] private int _bodyFontSize = 19;

    [Header("오브젝트 분류 색상 (제목·본문 강조 공통)")]
    [Tooltip("NPC 이름과 본문 강조 색상입니다.")]
    [SerializeField] private Color _npcColor = new(1.00f, 1.00f, 1.00f, 1.00f);
    [Tooltip("도착 지점(Goal) 이름과 본문 강조 색상입니다.")]
    [SerializeField] private Color _goalColor = new(0.98f, 0.86f, 0.42f, 1.00f);
    [Tooltip("함정(구멍·물웅덩이·불구덩이·바위가시) 이름과 본문 강조 색상입니다.")]
    [SerializeField] private Color _trapColor = new(0.80f, 0.62f, 1.00f, 1.00f);
    [Tooltip("장애물(일반 벽·얼음·나무·바위) 이름과 본문 강조 색상입니다.")]
    [SerializeField] private Color _obstacleColor = new(0.55f, 0.86f, 1.00f, 1.00f);
    [Tooltip("원소(불·물·흙·풀·바람) 이름과 본문 강조 색상입니다.")]
    [SerializeField] private Color _elementColor = new(0.55f, 0.90f, 0.60f, 1.00f);

    // 툴팁 UI 요소와 소속 Canvas 참조입니다.
    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _cardRect;
    private CanvasGroup _canvasGroup;
    private Image _panelImage;
    private Outline _panelOutline;
    private Image _accentImage;
    private Text _titleText;
    private Text _bodyText;
    private TextMeshProUGUI _titleTmpText;
    private TextMeshProUGUI _bodyTmpText;
    private LayoutElement _bodyLayout;

    // 현재 추적 중인 호버 칸과 체류 시간, 표시 상태입니다.
    private int _hoveredCell = -1;
    private MapObjectDefinition _hoveredDef;
    private bool _hoveredMobile;
    private bool _hoveredGoalBelow;
    private float _hoverTimer;
    private bool _isShowing;
    // 전체 화면 투명 컨테이너 Image를 무시하고 실제 버튼·보이는 패널만 판별하기 위한 재사용 버퍼입니다.
    private PointerEventData _pointerData;
    private readonly List<RaycastResult> _raycastResults = new();

    #endregion

    #region Public Properties

    /// <summary>현재 호버 힌트 카드가 화면에 표시 중이면 true입니다.</summary>
    internal bool IsTooltipVisible => _isShowing && _cardRect && _cardRect.gameObject.activeSelf;

    /// <summary>현재 마우스가 가리키고 있는 보드 칸 인덱스이며 대상이 없으면 -1입니다.</summary>
    internal int HoveredCell => _hoveredCell;

    /// <summary>호버 힌트 카드가 실제로 화면에 표시될 때 대상 칸과 오브젝트 종류를 알립니다.</summary>
    internal event System.Action<int, MapObjectType> TooltipShown;

    /// <summary>현재 툴팁에 표시 중인 제목 문자열입니다.</summary>
    internal string CurrentTitle => _titleTmpText ? _titleTmpText.text : (_titleText ? _titleText.text : string.Empty);

    /// <summary>현재 툴팁에 표시 중인 Rich Text 설명 문자열입니다.</summary>
    internal string CurrentBody => _bodyTmpText ? _bodyTmpText.text : (_bodyText ? _bodyText.text : string.Empty);

    /// <summary>TMP 모드로 생성된 제목 텍스트 컴포넌트입니다. Legacy 모드에서는 null입니다.</summary>
    internal TMP_Text TitleTmpText => _titleTmpText;

    /// <summary>TMP 모드로 생성된 본문 텍스트 컴포넌트입니다. Legacy 모드에서는 null입니다.</summary>
    internal TMP_Text BodyTmpText => _bodyTmpText;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>맵과 Canvas를 확보하고 호버 힌트 UI 카드를 런타임에 생성합니다.</summary>
    private void Awake()
    {
        if (!_map) _map = FindFirstObjectByType<PlayableCubemap>();
        _canvas = GetComponentInParent<Canvas>();
        if (_canvas) _canvasRect = _canvas.GetComponent<RectTransform>();
        BuildCardUI();
        HideImmediate();
    }

    /// <summary>비활성화 시 표시 중인 툴팁을 즉시 숨깁니다.</summary>
    private void OnDisable() => HideImmediate();

    /// <summary>매 프레임 마우스 커서 아래 오브젝트를 판별하고 1초 체류 시 툴팁을 표시합니다.</summary>
    private void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || !_map || !_cardRect || !_canvasRect)
        {
            HideImmediate();
            return;
        }

        Vector2 screenPos = mouse.position.ReadValue();
        EvaluatePointer(screenPos, Time.unscaledDeltaTime);
    }

    /// <summary>런타임에 생성한 툴팁 카드 오브젝트를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_cardRect) Destroy(_cardRect.gameObject);
    }

    #endregion

    #region Internal Methods

    /// <summary>지정한 화면 좌표와 경과 시간으로 호버 힌트 판정 및 표시를 갱신합니다.</summary>
    /// <param name="screenPos">스크린 공간 마우스 좌표(픽셀)입니다.</param>
    /// <param name="deltaTime">이전 프레임 이후 경과 시간(초)입니다.</param>
    /// <param name="ignoreUiCheck">자동화 검증에서 UI 포인터 차단을 생략할 때 true입니다.</param>
    internal void EvaluatePointer(Vector2 screenPos, float deltaTime, bool ignoreUiCheck = false)
    {
        if (!_map || !_cardRect || !_canvasRect)
        {
            HideImmediate();
            return;
        }

        if (screenPos.x < 0f || screenPos.y < 0f || screenPos.x > Screen.width || screenPos.y > Screen.height)
        {
            HideImmediate();
            return;
        }

        if (!ignoreUiCheck && IsPointerOverBlockingUI(screenPos))
        {
            HideImmediate();
            return;
        }

        var cam = _camera ? _camera : Utilities.Utility.MainCamera;
        if (!cam || (!_camera && !cam.isActiveAndEnabled)) cam = Camera.main;
        if (!cam)
        {
            HideImmediate();
            return;
        }

        Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
        worldPos.z = 0f;

        if (!_map.TryGetHoverCell(worldPos, out var info))
        {
            HideImmediate();
            return;
        }

        bool sameTarget = _hoveredCell == info.CellIndex && _hoveredDef == info.Definition &&
            _hoveredMobile == info.IsMobile && _hoveredGoalBelow == info.HasGoalBelow;

        if (!sameTarget)
        {
            _hoveredCell = info.CellIndex;
            _hoveredDef = info.Definition;
            _hoveredMobile = info.IsMobile;
            _hoveredGoalBelow = info.HasGoalBelow;
            _hoverTimer = 0f;
            _isShowing = false;
            _canvasGroup.alpha = 0f;
            _cardRect.gameObject.SetActive(false);
        }

        _hoverTimer += Mathf.Max(0f, deltaTime);
        if (_hoverTimer < _hoverDelay) return;

        if (!_isShowing)
        {
            PopulateCard(info);
            _isShowing = true;
            _cardRect.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_cardRect);
            TooltipShown?.Invoke(_hoveredCell, info.Definition ? info.Definition.ObjectType : MapObjectType.None);
        }

        _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, 1f,
            Mathf.Max(0f, deltaTime) / Mathf.Max(0.01f, _fadeDuration));
        PositionCard(screenPos);
    }

    /// <summary>설명 본문에 포함된 다른 오브젝트 명칭에 각 분류 색상의 Rich Text 태그를 적용합니다.</summary>
    /// <param name="rawDescription">원본 평문 설명입니다.</param>
    /// <returns>오브젝트 명칭이 색상 강조된 Rich Text 문자열입니다.</returns>
    internal string FormatRichDescription(string rawDescription)
    {
        if (string.IsNullOrEmpty(rawDescription)) return string.Empty;

        string npcHex = ColorUtility.ToHtmlStringRGB(_npcColor);
        string goalHex = ColorUtility.ToHtmlStringRGB(_goalColor);
        string trapHex = ColorUtility.ToHtmlStringRGB(_trapColor);
        string obstacleHex = ColorUtility.ToHtmlStringRGB(_obstacleColor);
        string elementHex = ColorUtility.ToHtmlStringRGB(_elementColor);

        return KeywordRegex.Replace(rawDescription, match =>
        {
            string word = match.Value;
            return word switch
            {
                "불가" or "물결" or "물음표" or "물체" or "불필요" => word,
                "NPC" => $"<color=#{npcHex}><b>{word}</b></color>",
                "도착 지점" or "도착지점" => $"<color=#{goalHex}><b>{word}</b></color>",
                "함정" or "구멍" or "물웅덩이" or "불구덩이" or "바위가시" or "가시" => $"<color=#{trapHex}><b>{word}</b></color>",
                "장애물" or "일반 벽" or "일반벽" or "얼음" or "나무" or "바위" => $"<color=#{obstacleHex}><b>{word}</b></color>",
                "원소" or "불" or "물" or "흙" or "풀" or "바람" => $"<color=#{elementHex}><b>{word}</b></color>",
                _ => word
            };
        });
    }

    /// <summary>표시 중인 호버 힌트를 즉시 숨기고 체류 타이머를 초기화합니다.</summary>
    internal void HideImmediate()
    {
        _hoveredCell = -1;
        _hoveredDef = null;
        _hoveredMobile = false;
        _hoveredGoalBelow = false;
        _hoverTimer = 0f;
        _isShowing = false;
        if (_canvasGroup) _canvasGroup.alpha = 0f;
        if (_cardRect && _cardRect.gameObject.activeSelf) _cardRect.gameObject.SetActive(false);
    }

    #endregion

    #region Private Methods

    /// <summary>도메인 재로드 비활성 환경에서도 공유 9-슬라이스 카드 텍스처를 초기화합니다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAsset()
    {
        _sharedCardSprite = null;
        _sharedCardTexture = null;
    }

    /// <summary>투명한 전체 화면 레이아웃 컨테이너를 제외하고 실제 버튼이나 보이는 UI 패널 위인지 판별합니다.</summary>
    /// <param name="screenPos">스크린 공간 마우스 좌표입니다.</param>
    /// <returns>실제 UI 버튼이나 불투명 패널 위에 커서가 있으면 true입니다.</returns>
    private bool IsPointerOverBlockingUI(Vector2 screenPos)
    {
        var eventSystem = EventSystem.current;
        if (!eventSystem) return false;

        _pointerData ??= new PointerEventData(eventSystem);
        _pointerData.position = screenPos;
        _raycastResults.Clear();
        eventSystem.RaycastAll(_pointerData, _raycastResults);
        for (int i = 0; i < _raycastResults.Count; i++)
        {
            var go = _raycastResults[i].gameObject;
            if (!go) continue;
            if (go.GetComponentInParent<Selectable>()) return true;
            if (go.TryGetComponent<Graphic>(out var graphic) && graphic.color.a > 0.05f) return true;
        }
        return false;
    }

    /// <summary>기존 ActionDialog 스타일과 조화되는 플로팅 호버 힌트 카드를 코드로 구성합니다.</summary>
    private void BuildCardUI()
    {
        if (_cardRect || !_canvasRect) return;

        var font = _fontAsset ? null : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var cardObj = new GameObject("ObjectHoverTooltipCard", typeof(RectTransform));
        cardObj.layer = gameObject.layer;
        _cardRect = cardObj.GetComponent<RectTransform>();
        // ActionDialog보다 아래, 일반 버튼보다 위에 놓이도록 같은 부모에 배치합니다.
        _cardRect.SetParent(transform, false);
        _cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        _cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        _cardRect.pivot = new Vector2(0f, 1f);

        _canvasGroup = cardObj.AddComponent<CanvasGroup>();
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
        _canvasGroup.alpha = 0f;

        _panelImage = cardObj.AddComponent<Image>();
        _panelImage.sprite = ResolveCardSprite();
        _panelImage.type = Image.Type.Sliced;
        _panelImage.color = _panelColor;
        _panelImage.raycastTarget = false;

        _panelOutline = cardObj.AddComponent<Outline>();
        _panelOutline.effectColor = _borderColor;
        _panelOutline.effectDistance = new Vector2(1.5f, -1.5f);

        var shadow = cardObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.42f);
        shadow.effectDistance = new Vector2(0f, -6f);

        var layout = cardObj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 14, 16);
        layout.spacing = 9f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = cardObj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 상단 카테고리 색상 강조 바
        var accentObj = new GameObject("Accent", typeof(RectTransform));
        accentObj.transform.SetParent(_cardRect, false);
        _accentImage = accentObj.AddComponent<Image>();
        _accentImage.color = _npcColor;
        _accentImage.raycastTarget = false;
        var accentLayout = accentObj.AddComponent<LayoutElement>();
        accentLayout.minHeight = 4f;
        accentLayout.preferredHeight = 4f;

        // 오브젝트 이름 (중앙 정렬, 분류 색상)
        var titleObj = new GameObject("Title", typeof(RectTransform));
        titleObj.transform.SetParent(_cardRect, false);
        if (_fontAsset)
        {
            _titleTmpText = titleObj.AddComponent<TextMeshProUGUI>();
            _titleTmpText.font = _fontAsset;
            if (_fontAsset.material) _titleTmpText.fontSharedMaterial = _fontAsset.material;
            _titleTmpText.fontSize = _titleFontSize;
            _titleTmpText.fontStyle = FontStyles.Bold;
            _titleTmpText.alignment = TextAlignmentOptions.Center;
            _titleTmpText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleTmpText.overflowMode = TextOverflowModes.Overflow;
            _titleTmpText.richText = true;
            _titleTmpText.raycastTarget = false;
        }
        else
        {
            _titleText = titleObj.AddComponent<Text>();
            _titleText.font = font;
            _titleText.fontSize = _titleFontSize;
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.alignment = TextAnchor.MiddleCenter;
            _titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleText.verticalOverflow = VerticalWrapMode.Overflow;
            _titleText.supportRichText = true;
            _titleText.raycastTarget = false;
        }

        // 이름과 설명 사이 은은한 구분선
        var dividerObj = new GameObject("Divider", typeof(RectTransform));
        dividerObj.transform.SetParent(_cardRect, false);
        var dividerImg = dividerObj.AddComponent<Image>();
        dividerImg.color = new Color(1f, 1f, 1f, 0.14f);
        dividerImg.raycastTarget = false;
        var dividerLayout = dividerObj.AddComponent<LayoutElement>();
        dividerLayout.minHeight = 1.5f;
        dividerLayout.preferredHeight = 1.5f;

        // 설명 본문 (중앙 정렬, 키워드 Rich Text 강조)
        var bodyObj = new GameObject("Body", typeof(RectTransform));
        bodyObj.transform.SetParent(_cardRect, false);
        if (_fontAsset)
        {
            _bodyTmpText = bodyObj.AddComponent<TextMeshProUGUI>();
            _bodyTmpText.font = _fontAsset;
            if (_fontAsset.material) _bodyTmpText.fontSharedMaterial = _fontAsset.material;
            _bodyTmpText.fontSize = _bodyFontSize;
            _bodyTmpText.lineSpacing = 12f;
            _bodyTmpText.alignment = TextAlignmentOptions.Top;
            _bodyTmpText.textWrappingMode = TextWrappingModes.Normal;
            _bodyTmpText.overflowMode = TextOverflowModes.Overflow;
            _bodyTmpText.color = _bodyTextColor;
            _bodyTmpText.richText = true;
            _bodyTmpText.raycastTarget = false;
        }
        else
        {
            _bodyText = bodyObj.AddComponent<Text>();
            _bodyText.font = font;
            _bodyText.fontSize = _bodyFontSize;
            _bodyText.lineSpacing = 1.28f;
            _bodyText.alignment = TextAnchor.UpperCenter;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _bodyText.color = _bodyTextColor;
            _bodyText.supportRichText = true;
            _bodyText.raycastTarget = false;
        }
        _bodyLayout = bodyObj.AddComponent<LayoutElement>();
    }

    /// <summary>호버 대상의 분류 색상, 이름, 상태와 키워드 강조 본문을 카드에 반영합니다.</summary>
    /// <param name="info">현재 호버 중인 타일의 오브젝트 정보입니다.</param>
    private void PopulateCard(PlayableCubemap.HoverCellInfo info)
    {
        Color categoryColor = GetCategoryColor(info.Definition.ObjectType);
        string displayName = string.IsNullOrWhiteSpace(info.Definition.DisplayName)
            ? info.Definition.name : info.Definition.DisplayName;
        if (info.IsMobile) displayName += " (이동 가능)";

        string rawBody = info.IsMobile && !string.IsNullOrWhiteSpace(info.Definition.MobileTooltipDescription)
            ? info.Definition.MobileTooltipDescription
            : info.Definition.TooltipDescription;
        if (string.IsNullOrWhiteSpace(rawBody))
            rawBody = FallbackDescription(info.Definition, info.IsMobile);
        if (info.HasGoalBelow)
            rawBody += "\n(아래 칸: 도착 지점)";

        _panelImage.color = _panelColor;
        _panelOutline.effectColor = _borderColor;
        _accentImage.color = new Color(categoryColor.r, categoryColor.g, categoryColor.b, 0.85f);

        string formattedBody = FormatRichDescription(rawBody);
        float maxBodyWidth = Mathf.Max(220f, _maxWidth - 44f);
        if (_titleTmpText && _bodyTmpText)
        {
            _titleTmpText.fontSize = _titleFontSize;
            _titleTmpText.color = categoryColor;
            _titleTmpText.text = displayName;

            _bodyTmpText.fontSize = _bodyFontSize;
            _bodyTmpText.color = _bodyTextColor;
            _bodyTmpText.text = formattedBody;

            // 짧은 문장은 컴팩트하게, 긴 문장은 최대 폭 안에서 깔끔하게 줄바꿈되도록 비래핑 폭을 먼저 측정합니다.
            _bodyLayout.preferredWidth = -1f;
            float naturalWidth = _bodyTmpText.GetPreferredValues(formattedBody).x;
            _bodyLayout.preferredWidth = Mathf.Min(Mathf.Max(naturalWidth + 6f, 220f), maxBodyWidth);
        }
        else
        {
            _titleText.fontSize = _titleFontSize;
            _titleText.color = categoryColor;
            _titleText.text = displayName;

            _bodyText.fontSize = _bodyFontSize;
            _bodyText.color = _bodyTextColor;
            _bodyText.text = formattedBody;

            // 짧은 문장은 컴팩트하게, 긴 문장은 최대 폭 안에서 깔끔하게 줄바꿈되도록 비래핑 폭을 먼저 측정합니다.
            _bodyLayout.preferredWidth = -1f;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Overflow;
            float naturalWidth = _bodyText.preferredWidth;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyLayout.preferredWidth = Mathf.Min(Mathf.Max(naturalWidth + 6f, 220f), maxBodyWidth);
        }
    }

    /// <summary>툴팁 카드를 커서 옆에 배치하고 화면 경계 밖으로 잘리지 않도록 자동 반전·클램핑합니다.</summary>
    /// <param name="screenPos">스크린 공간 마우스 좌표입니다.</param>
    private void PositionCard(Vector2 screenPos)
    {
        Camera uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPos, uiCam, out var localPoint))
            return;

        Vector2 size = _cardRect.rect.size;
        Rect bounds = _canvasRect.rect;
        float x = localPoint.x + _cursorOffset.x;
        float y = localPoint.y + _cursorOffset.y;

        if (x + size.x > bounds.xMax - _screenMargin)
            x = localPoint.x - Mathf.Abs(_cursorOffset.x) - size.x;
        if (y - size.y < bounds.yMin + _screenMargin)
            y = localPoint.y + Mathf.Abs(_cursorOffset.y) + size.y;

        x = Mathf.Clamp(x, bounds.xMin + _screenMargin, bounds.xMax - _screenMargin - size.x);
        y = Mathf.Clamp(y, bounds.yMin + _screenMargin + size.y, bounds.yMax - _screenMargin);
        _cardRect.anchoredPosition = new Vector2(x, y);
    }

    /// <summary>오브젝트 분류에 대응하는 제목 및 강조 색상을 반환합니다.</summary>
    /// <param name="type">오브젝트 대분류입니다.</param>
    /// <returns>해당 분류의 표시 색상입니다.</returns>
    private Color GetCategoryColor(MapObjectType type) => type switch
    {
        MapObjectType.Npc => _npcColor,
        MapObjectType.Goal => _goalColor,
        MapObjectType.Dig => _trapColor,
        MapObjectType.StaticWall or MapObjectType.InteractableWall => _obstacleColor,
        MapObjectType.Item => _elementColor,
        _ => _bodyTextColor
    };

    /// <summary>에셋 설명이 비어 있을 때 최소 안내 문구를 반환합니다.</summary>
    private static string FallbackDescription(MapObjectDefinition definition, bool isMobile) =>
        definition.ObjectType switch
        {
            MapObjectType.Npc => "앞 → 오른쪽 → 왼쪽 순서로 자동 이동합니다.",
            MapObjectType.Goal => "NPC가 도달하면 스테이지 클리어!",
            MapObjectType.Dig => "NPC가 닿으면 실패하는 함정입니다.",
            MapObjectType.StaticWall => "이동을 막는 고정 벽입니다.",
            MapObjectType.InteractableWall => isMobile
                ? "밀어서 이동 및 원소·함정과 반응할 수 있습니다."
                : "NPC 길을 막는 장애물입니다.",
            MapObjectType.Item => "밀어서 오브젝트와 상호작용하는 원소입니다.",
            _ => string.Empty
        };

    /// <summary>부드러운 둥근 모서리의 9-슬라이스 카드 스프라이트를 1회 생성해 공유합니다.</summary>
    private static Sprite ResolveCardSprite()
    {
        if (_sharedCardSprite) return _sharedCardSprite;

        _sharedCardTexture = new Texture2D(CardTextureSize, CardTextureSize, TextureFormat.RGBA32, false)
        {
            name = "HoverTooltipCardTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float half = (CardTextureSize - 1) * 0.5f;
        float inner = half - CardCornerRadius;
        var pixels = new Color32[CardTextureSize * CardTextureSize];
        for (int y = 0; y < CardTextureSize; y++)
            for (int x = 0; x < CardTextureSize; x++)
            {
                float qx = Mathf.Max(Mathf.Abs(x - half) - inner, 0f);
                float qy = Mathf.Max(Mathf.Abs(y - half) - inner, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) - CardCornerRadius;
                float u = Mathf.InverseLerp(0.8f, -0.8f, dist);
                byte a = (byte)Mathf.RoundToInt(u * 255f);
                pixels[y * CardTextureSize + x] = new Color32(255, 255, 255, a);
            }

        _sharedCardTexture.SetPixels32(pixels);
        _sharedCardTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        Vector4 border = new(CardCornerRadius + 2, CardCornerRadius + 2, CardCornerRadius + 2, CardCornerRadius + 2);
        _sharedCardSprite = Sprite.Create(_sharedCardTexture,
            new Rect(0f, 0f, CardTextureSize, CardTextureSize),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        _sharedCardSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedCardSprite;
    }

    #endregion
}
