using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>01.Tutorial의 1차/2차 NPC 시작 버튼 반짝임, 일시정지 || + ESC 키캡, 팝업 재시작 버튼 강조를 그립니다.</summary>
[DisallowMultipleComponent]
public sealed class TutorialClearGuide : MonoBehaviour
{
    #region Constants and Fields

    [Header("연결 참조")]
    [Tooltip("1차(흙 생성) 및 2차 강화(풀 생성) 강조를 표시할 NPC 시작 버튼입니다.")]
    [SerializeField] private Button _startNpcButton;
    [Tooltip("NPC 한 바퀴 관찰 후 강조할 우상단 일시정지(||) 버튼입니다.")]
    [SerializeField] private Button _pauseButton;
    [Tooltip("일시정지 팝업 내부에서 강조할 재시작 버튼입니다.")]
    [SerializeField] private Button _restartButton;
    [Tooltip("ESC 글자가 그려진 키캡 윗면 스프라이트입니다.")]
    [SerializeField] private Sprite _escKeySprite;
    [Tooltip("키캡 받침 스프라이트(Base.png)입니다.")]
    [SerializeField] private Sprite _baseSprite;
    [Tooltip("키캡 주변 발광 스프라이트(Glow.png)입니다.")]
    [SerializeField] private Sprite _glowSprite;

    [Header("1차 NPC 시작 버튼 강조 (일반)")]
    [Tooltip("1차(흙 생성 후) NPC 시작 버튼의 최대 발광량입니다.")]
    [SerializeField, Range(0f, 1f)] private float _normalBrightness = 0.75f;
    [Tooltip("1차 NPC 시작 버튼 강조의 최대 배율입니다.")]
    [SerializeField, Range(1f, 1.3f)] private float _normalPulseScale = 1.07f;
    [Tooltip("1차 NPC 시작 버튼 반짝임 한 주기(초)입니다.")]
    [SerializeField, Min(0.1f)] private float _normalPulseSeconds = 1.2f;

    [Header("2차 NPC 시작 버튼 강조 (풀 생성 후 강화)")]
    [Tooltip("2차(풀 생성 후) NPC 시작 버튼의 최대 발광량입니다.")]
    [SerializeField, Range(0f, 1f)] private float _finalBrightness = 1f;
    [Tooltip("2차 NPC 시작 버튼 강조의 최대 배율입니다.")]
    [SerializeField, Range(1f, 1.4f)] private float _finalPulseScale = 1.15f;
    [Tooltip("2차 NPC 시작 버튼 반짝임 한 주기(초)입니다. 1차보다 빠르고 강하게 반짝입니다.")]
    [SerializeField, Min(0.1f)] private float _finalPulseSeconds = 0.65f;

    [Header("일시정지 || + 하단 ESC 키캡 설정")]
    [Tooltip("일시정지 버튼 강조 최대 발광량입니다.")]
    [SerializeField, Range(0f, 1f)] private float _pauseBrightness = 0.85f;
    [Tooltip("일시정지 버튼 강조 최대 배율입니다.")]
    [SerializeField, Range(1f, 1.4f)] private float _pausePulseScale = 1.14f;
    [Tooltip("일시정지 버튼 아래에 표시할 ESC 키캡 크기(px)입니다.")]
    [SerializeField, Min(32f)] private float _escKeySize = 86f;
    [Tooltip("일시정지 버튼 하단 가장자리에서 ESC 키캡 중심까지의 아래쪽 간격(px)입니다.")]
    [SerializeField] private float _escOffsetY = -62f;
    [Tooltip("키 크기 대비 눌림 깊이 비율입니다.")]
    [SerializeField, Range(0f, 0.12f)] private float _depth = 0.08f;
    [Tooltip("ESC 키캡 자동 눌림 시범 간격(초)입니다.")]
    [SerializeField, Min(0.4f)] private float _escInterval = 1.2f;
    [Tooltip("ESC 키캡 퇴장 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.25f;

    [Header("일시정지 팝업 재시작 버튼 강조")]
    [Tooltip("팝업 내 재시작 버튼 강조 최대 발광량입니다.")]
    [SerializeField, Range(0f, 1f)] private float _restartBrightness = 0.85f;
    [Tooltip("팝업 내 재시작 버튼 강조 최대 배율입니다.")]
    [SerializeField, Range(1f, 1.3f)] private float _restartPulseScale = 1.08f;

    // 버튼 위에 겹치는 반짝임 오버레이 참조입니다.
    private Image _startPulse;
    private Image _startOuterGlow;
    private Image _pausePulse;
    private Image _restartPulse;

    // 일시정지 버튼 하단에 붙는 UI 3레이어 ESC 키캡입니다.
    private RectTransform _escRoot;
    private Image _escGlow;
    private Image _escBase;
    private Image _escTop;

    // 각 연출의 독립 경과 시간입니다.
    private float _startClock;
    private float _pauseClock;
    private float _restartClock;
    private float _escAge;
    private float _escExit;

    #endregion

    #region Public Properties

    /// <summary>NPC 시작 버튼 강조가 현재 표시 중이면 true입니다.</summary>
    internal bool IsStartNpcShowing => _startPulse && _startPulse.enabled;

    /// <summary>2차 강화 NPC 시작 버튼 이중 글로우가 현재 표시 중이면 true입니다.</summary>
    internal bool IsEnhancedStartNpcShowing => _startOuterGlow && _startOuterGlow.enabled;

    /// <summary>일시정지 버튼 강조 또는 ESC 키캡이 현재 표시 중이면 true입니다.</summary>
    internal bool IsPauseEscShowing => (_pausePulse && _pausePulse.enabled) || (_escRoot && _escRoot.gameObject.activeSelf);

    /// <summary>일시정지 팝업 재시작 버튼 강조가 현재 표시 중이면 true입니다.</summary>
    internal bool IsPopupRestartShowing => _restartPulse && _restartPulse.enabled;

    #endregion

    #region Internal Methods

    /// <summary>NPC 시작 버튼에 1차 일반 또는 2차 강화 반짝임을 갱신합니다.</summary>
    /// <param name="enhanced">풀 생성 후 클리어 직전 강화 반짝임이면 true입니다.</param>
    internal void TickStartNpc(bool enhanced)
    {
        if (!EnsureStartNpcVisuals()) return;

        HidePauseEsc();
        HidePopupRestart();

        float dt = Time.unscaledDeltaTime;
        _startClock += dt;

        float period = enhanced ? _finalPulseSeconds : _normalPulseSeconds;
        float brightness = enhanced ? _finalBrightness : _normalBrightness;
        float maxScale = enhanced ? _finalPulseScale : _normalPulseScale;
        float wave = 0.5f - 0.5f * Mathf.Cos(_startClock * (2f * Mathf.PI / period));

        bool interactable = _startNpcButton.IsInteractable();
        bool hover = IsPointerOver(_startNpcButton.image);
        float strength = hover ? 1f : wave;

        _startPulse.enabled = interactable;
        _startPulse.transform.localScale = Vector3.one * Mathf.Lerp(1f, maxScale, strength);
        _startPulse.color = enhanced
            ? new Color(1f, Mathf.Lerp(0.84f, 1f, strength), Mathf.Lerp(0.18f, 0.55f, strength),
                brightness * (0.35f + 0.65f * strength))
            : new Color(1f, hover ? 1f : 0.87f, 0.32f, brightness * (0.2f + 0.8f * strength));

        if (_startOuterGlow)
        {
            _startOuterGlow.enabled = interactable && enhanced;
            if (_startOuterGlow.enabled)
            {
                float haloWave = 0.5f - 0.5f * Mathf.Cos(_startClock * (2f * Mathf.PI / period) - 0.7f);
                _startOuterGlow.transform.localScale = Vector3.one * Mathf.Lerp(1.06f, maxScale + 0.14f, haloWave);
                _startOuterGlow.color = new Color(1f, 0.94f, 0.42f, 0.55f * (0.3f + 0.7f * haloWave));
            }
        }
    }

    /// <summary>우상단 일시정지 || 버튼 반짝임과 바로 아래 ESC 키캡 시범·퇴장을 갱신합니다.</summary>
    /// <param name="exiting">일시정지가 눌려 ESC 키캡 퇴장 중이면 true입니다.</param>
    /// <returns>ESC 키캡 퇴장이 완료되면 true입니다.</returns>
    internal bool TickPauseAndEsc(bool exiting)
    {
        HideStartNpc();
        if (!EnsurePauseEscVisuals()) return exiting;

        float dt = Time.unscaledDeltaTime;
        _escAge += dt;

        if (exiting)
        {
            if (_pausePulse) _pausePulse.enabled = false;
            _escExit += dt;
        }
        else
        {
            _pauseClock += dt;
            float wave = 0.5f - 0.5f * Mathf.Cos(_pauseClock * (2f * Mathf.PI / _normalPulseSeconds));
            bool hover = IsPointerOver(_pauseButton.image);
            float strength = hover ? 1f : wave;
            _pausePulse.enabled = _pauseButton.IsInteractable();
            _pausePulse.transform.localScale = Vector3.one * Mathf.Lerp(1f, _pausePulseScale, strength);
            _pausePulse.color = new Color(1f, hover ? 1f : 0.87f, 0.32f, _pauseBrightness * (0.2f + 0.8f * strength));
        }

        if (!_escRoot.gameObject.activeSelf)
            _escRoot.gameObject.SetActive(true);

        float fade = exiting ? Mathf.SmoothStep(0f, 1f, (_escExit - 0.1f) / _fadeSeconds) : 0f;
        float enter = exiting ? 1f : Mathf.SmoothStep(0f, 1f, _escAge / 0.3f);
        float cycle = (_escAge - 0.45f) % _escInterval;
        float press = exiting ? 1f
            : (_escAge >= 0.45f && cycle >= 0f && cycle < 0.37f
                ? Mathf.Clamp01(Mathf.Min(cycle / 0.1f, (0.37f - cycle) / 0.15f))
                : 0f);

        float scale = (0.8f + 0.2f * enter) * (1f - fade * 0.3f);
        float alpha = enter * (1f - fade);
        float light = 0.5f + 0.2f * Mathf.Sin(_escAge * 5f);

        _escRoot.anchoredPosition = new Vector2(0f, _escOffsetY + 18f * (1f - enter));
        _escRoot.sizeDelta = new Vector2(_escKeySize, _escKeySize);
        _escRoot.localScale = Vector3.one * scale;

        _escTop.rectTransform.anchoredPosition = Vector2.down * (_escKeySize * _depth * press);
        _escTop.color = new Color(1f, 1f - press * 0.12f, 1f - press * 0.55f, alpha);
        _escBase.color = new Color(1f, 1f, 1f, alpha);
        _escGlow.color = new Color(1f, 1f, 1f, alpha * Mathf.Lerp(light, 1f, press));

        if (exiting && fade >= 1f)
        {
            HidePauseEsc();
            return true;
        }
        return false;
    }

    /// <summary>일시정지 팝업 내부의 재시작 버튼 반짝임을 갱신합니다.</summary>
    internal void TickPopupRestart()
    {
        HideStartNpc();
        if (!EnsurePopupRestartVisuals()) return;

        _restartClock += Time.unscaledDeltaTime;
        float wave = 0.5f - 0.5f * Mathf.Cos(_restartClock * (2f * Mathf.PI / _normalPulseSeconds));
        bool hover = IsPointerOver(_restartButton.image);
        float strength = hover ? 1f : wave;

        _restartPulse.enabled = _restartButton.gameObject.activeInHierarchy && _restartButton.IsInteractable();
        _restartPulse.transform.localScale = Vector3.one * Mathf.Lerp(1f, _restartPulseScale, strength);
        _restartPulse.color = new Color(1f, hover ? 1f : 0.87f, 0.32f, _restartBrightness * (0.25f + 0.75f * strength));
    }

    /// <summary>NPC 시작 버튼 강조만 숨깁니다.</summary>
    internal void HideStartNpc()
    {
        if (_startPulse) _startPulse.enabled = false;
        if (_startOuterGlow) _startOuterGlow.enabled = false;
    }

    /// <summary>일시정지 버튼 강조와 ESC 키캡을 숨깁니다.</summary>
    internal void HidePauseEsc()
    {
        if (_pausePulse) _pausePulse.enabled = false;
        if (_escRoot) _escRoot.gameObject.SetActive(false);
    }

    /// <summary>일시정지 팝업 재시작 버튼 강조만 숨깁니다.</summary>
    internal void HidePopupRestart()
    {
        if (_restartPulse) _restartPulse.enabled = false;
    }

    /// <summary>클리어 안내의 모든 시각 요소를 숨깁니다.</summary>
    internal void HideAll()
    {
        HideStartNpc();
        HidePauseEsc();
        HidePopupRestart();
    }

    /// <summary>새 배치나 재시작 시 모든 연출 시간과 표시를 초기화합니다.</summary>
    internal void ResetVisuals()
    {
        HideAll();
        _startClock = _pauseClock = _restartClock = _escAge = _escExit = 0f;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>비활성화 중에는 표시를 숨깁니다.</summary>
    private void OnDisable() => HideAll();

    /// <summary>버튼 하위에 동적으로 생성한 강조 및 키캡 오브젝트를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_startPulse) Destroy(_startPulse.gameObject);
        if (_startOuterGlow) Destroy(_startOuterGlow.gameObject);
        if (_pausePulse) Destroy(_pausePulse.gameObject);
        if (_restartPulse) Destroy(_restartPulse.gameObject);
        if (_escRoot) Destroy(_escRoot.gameObject);
    }

    #endregion

    #region Private Methods

    private bool EnsureStartNpcVisuals()
    {
        if (!_startNpcButton || !_startNpcButton.image) return false;
        if (!_startPulse)
            _startPulse = CreateButtonPulse(_startNpcButton.image, "TutorialStartNpcPulse", new Vector2(5f, 5f));
        if (!_startOuterGlow)
            _startOuterGlow = CreateButtonPulse(_startNpcButton.image, "TutorialStartNpcOuterGlow", new Vector2(10f, 10f));
        return true;
    }

    private bool EnsurePauseEscVisuals()
    {
        if (!_pauseButton || !_pauseButton.image || !_escKeySprite || !_baseSprite || !_glowSprite)
            return false;
        if (!_pausePulse)
            _pausePulse = CreateButtonPulse(_pauseButton.image, "TutorialPausePulse", new Vector2(4f, 4f));
        if (!_escRoot)
        {
            var rootGo = new GameObject("TutorialPauseKeyEsc", typeof(RectTransform));
            rootGo.transform.SetParent(_pauseButton.transform, false);
            _escRoot = rootGo.GetComponent<RectTransform>();
            _escRoot.anchorMin = new Vector2(0.5f, 0f);
            _escRoot.anchorMax = new Vector2(0.5f, 0f);
            _escRoot.pivot = new Vector2(0.5f, 0.5f);
            _escRoot.anchoredPosition = new Vector2(0f, _escOffsetY);
            _escRoot.sizeDelta = new Vector2(_escKeySize, _escKeySize);

            _escGlow = CreateKeyLayer(_escRoot, "Glow", _glowSprite);
            _escBase = CreateKeyLayer(_escRoot, "Base", _baseSprite);
            _escTop = CreateKeyLayer(_escRoot, "Top", _escKeySprite);
            rootGo.SetActive(false);
        }
        return true;
    }

    private bool EnsurePopupRestartVisuals()
    {
        if (!_restartButton || !_restartButton.image) return false;
        if (!_restartPulse)
            _restartPulse = CreateButtonPulse(_restartButton.image, "TutorialPopupRestartPulse", new Vector2(4f, 4f));
        return true;
    }

    /// <summary>버튼 배경 위·텍스트 뒤에 클릭을 가로채지 않는 강조 오버레이를 생성합니다.</summary>
    private static Image CreateButtonPulse(Image targetImage, string objectName, Vector2 outlineDistance)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(targetImage.transform, false);
        go.transform.SetAsFirstSibling();

        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = targetImage.sprite;
        image.type = targetImage.type;
        image.preserveAspect = targetImage.preserveAspect;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.sizeDelta = Vector2.zero;

        var outline = go.AddComponent<Outline>();
        outline.effectDistance = outlineDistance;
        outline.effectColor = new Color(1f, 0.84f, 0.22f, 0.6f);
        image.enabled = false;
        return image;
    }

    private static Image CreateKeyLayer(RectTransform parent, string layerName, Sprite sprite)
    {
        var go = new GameObject(layerName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static bool IsPointerOver(Image target)
    {
        var mouse = Mouse.current;
        return mouse != null && target &&
            RectTransformUtility.RectangleContainsScreenPoint(target.rectTransform, mouse.position.ReadValue());
    }

    #endregion
}
