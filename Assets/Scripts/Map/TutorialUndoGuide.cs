using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>뒤로가기(Undo) 버튼의 반짝임 강조와 버튼 위 Z 키캡 시범·퇴장 연출을 그립니다.</summary>
[DisallowMultipleComponent]
public sealed class TutorialUndoGuide : MonoBehaviour
{
    #region Constants and Fields

    [Header("연결 참조")]
    [Tooltip("반짝임 강조와 Z 키캡을 붙일 뒤로가기(Undo) 버튼입니다.")]
    [SerializeField] private Button _undoButton;
    [Tooltip("Z 글자가 그려진 키캡 윗면 스프라이트입니다.")]
    [SerializeField] private Sprite _zKeySprite;
    [Tooltip("키캡 받침 스프라이트(Base.png)입니다.")]
    [SerializeField] private Sprite _baseSprite;
    [Tooltip("키캡 주변 발광 스프라이트(Glow.png)입니다.")]
    [SerializeField] private Sprite _glowSprite;

    [Header("뒤로가기 버튼 강조 설정")]
    [Tooltip("뒤로가기 버튼 강조 최대 발광량입니다.")]
    [SerializeField, Range(0f, 1f)] private float _brightness = 0.8f;
    [Tooltip("강조 오버레이의 최대 배율입니다.")]
    [SerializeField, Range(1f, 1.4f)] private float _pulseScale = 1.08f;
    [Tooltip("버튼 반짝임 한 주기(초)입니다.")]
    [SerializeField, Min(0.1f)] private float _pulseSeconds = 1.2f;

    [Header("Z 키캡 연출 설정")]
    [Tooltip("뒤로가기 버튼 위에 표시할 Z 키캡 크기(px)입니다.")]
    [SerializeField, Min(32f)] private float _keySize = 96f;
    [Tooltip("뒤로가기 버튼 상단 가장자리에서 Z 키캡 중심까지의 세로 간격(px)입니다.")]
    [SerializeField] private float _keyOffsetY = 66f;
    [Tooltip("키 크기 대비 눌림 깊이 비율입니다.")]
    [SerializeField, Range(0f, 0.12f)] private float _depth = 0.08f;
    [Tooltip("Z 키캡 자동 눌림 시범 간격(초)입니다.")]
    [SerializeField, Min(0.4f)] private float _interval = 1.2f;
    [Tooltip("Z 키캡 퇴장 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.25f;

    // 원본 버튼의 색과 클릭 영역을 건드리지 않고 겹치는 반짝임 이미지입니다.
    private Image _pulseImage;
    // 뒤로가기 버튼 위에 붙는 UI 3레이어 Z 키캡입니다.
    private RectTransform _keyRoot;
    private Image _glowImage;
    private Image _baseImage;
    private Image _topImage;
    // 등장, 시범과 퇴장 진행 시간입니다.
    private float _pulse, _age, _exit;

    #endregion

    #region Public Properties

    /// <summary>강조 이미지 또는 Z 키캡이 현재 화면에 표시 중이면 true입니다.</summary>
    internal bool IsShowing => (_pulseImage && _pulseImage.enabled) || (_keyRoot && _keyRoot.gameObject.activeSelf);

    #endregion

    #region Internal Methods

    /// <summary>뒤로가기 버튼 반짝임과 버튼 위 Z 키캡 연출을 갱신합니다.</summary>
    /// <param name="exiting">뒤로가기가 실행되어 퇴장 연출 중이면 true입니다.</param>
    /// <returns>퇴장 연출이 완전히 끝나면 true입니다.</returns>
    internal bool Tick(bool exiting)
    {
        if (!EnsureVisuals()) return exiting;

        float dt = Time.deltaTime;
        _age += dt;

        if (exiting)
        {
            if (_pulseImage) _pulseImage.enabled = false;
            _exit += dt;
        }
        else
        {
            UpdateButtonPulse(dt);
        }

        if (!_keyRoot.gameObject.activeSelf)
            _keyRoot.gameObject.SetActive(true);

        float fade = exiting ? Mathf.SmoothStep(0f, 1f, (_exit - 0.1f) / _fadeSeconds) : 0f;
        float enter = exiting ? 1f : Mathf.SmoothStep(0f, 1f, _age / 0.3f);
        float cycle = (_age - 0.45f) % _interval;
        float press = exiting ? 1f
            : (_age >= 0.45f && cycle >= 0f && cycle < 0.37f
                ? Mathf.Clamp01(Mathf.Min(cycle / 0.1f, (0.37f - cycle) / 0.15f))
                : 0f);

        float scale = (0.8f + 0.2f * enter) * (1f - fade * 0.3f);
        float alpha = enter * (1f - fade);
        float light = 0.5f + 0.2f * Mathf.Sin(_age * 5f);

        _keyRoot.anchoredPosition = new Vector2(0f, _keyOffsetY - 18f * (1f - enter));
        _keyRoot.sizeDelta = new Vector2(_keySize, _keySize);
        _keyRoot.localScale = Vector3.one * scale;

        _topImage.rectTransform.anchoredPosition = Vector2.down * (_keySize * _depth * press);
        _topImage.color = new Color(1f, 1f - press * 0.12f, 1f - press * 0.55f, alpha);
        _baseImage.color = new Color(1f, 1f, 1f, alpha);
        _glowImage.color = new Color(1f, 1f, 1f, alpha * Mathf.Lerp(light, 1f, press));

        if (exiting && fade >= 1f)
        {
            Hide();
            return true;
        }
        return false;
    }

    /// <summary>강조 이미지와 Z 키캡을 화면에서 숨깁니다.</summary>
    internal void Hide()
    {
        if (_pulseImage) _pulseImage.enabled = false;
        if (_keyRoot) _keyRoot.gameObject.SetActive(false);
    }

    /// <summary>새 배치나 재시작 시 연출 시간과 표시를 초기화합니다.</summary>
    internal void ResetVisuals()
    {
        Hide();
        _pulse = _age = _exit = 0f;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>비활성화 중에는 표시를 숨깁니다.</summary>
    private void OnDisable() => Hide();

    /// <summary>버튼 하위에 동적으로 생성한 표시 오브젝트를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_pulseImage) Destroy(_pulseImage.gameObject);
        if (_keyRoot) Destroy(_keyRoot.gameObject);
    }

    #endregion

    #region Private Methods

    /// <summary>뒤로가기 버튼 반짝임과 UI 3레이어 Z 키캡이 없으면 1회 생성합니다.</summary>
    /// <returns>필요한 참조가 준비되어 표시할 수 있으면 true입니다.</returns>
    private bool EnsureVisuals()
    {
        if (!_undoButton || !_undoButton.image || !_zKeySprite || !_baseSprite || !_glowSprite)
            return false;

        if (!_pulseImage)
        {
            var pulseGo = new GameObject("TutorialUndoPulse", typeof(RectTransform), typeof(Image));
            pulseGo.transform.SetParent(_undoButton.image.transform, false);
            // 버튼 텍스트(뒤로가기)를 가리지 않고 배경 위·텍스트 뒤에 반짝임을 배치합니다.
            pulseGo.transform.SetAsFirstSibling();
            _pulseImage = pulseGo.GetComponent<Image>();
            _pulseImage.raycastTarget = false;
            _pulseImage.sprite = _undoButton.image.sprite;
            _pulseImage.type = _undoButton.image.type;
            _pulseImage.preserveAspect = _undoButton.image.preserveAspect;
            _pulseImage.rectTransform.anchorMin = Vector2.zero;
            _pulseImage.rectTransform.anchorMax = Vector2.one;
            _pulseImage.rectTransform.sizeDelta = Vector2.zero;

            var glow = pulseGo.AddComponent<Outline>();
            glow.effectDistance = new Vector2(4f, 4f);
            glow.effectColor = new Color(1f, 0.8f, 0.2f, 0.5f);
            _pulseImage.enabled = false;
        }

        if (!_keyRoot)
        {
            var rootGo = new GameObject("TutorialUndoKeyZ", typeof(RectTransform));
            rootGo.transform.SetParent(_undoButton.transform, false);
            _keyRoot = rootGo.GetComponent<RectTransform>();
            _keyRoot.anchorMin = new Vector2(0.5f, 1f);
            _keyRoot.anchorMax = new Vector2(0.5f, 1f);
            _keyRoot.pivot = new Vector2(0.5f, 0.5f);
            _keyRoot.anchoredPosition = new Vector2(0f, _keyOffsetY);
            _keyRoot.sizeDelta = new Vector2(_keySize, _keySize);

            _glowImage = CreateKeyLayer(_keyRoot, "Glow", _glowSprite);
            _baseImage = CreateKeyLayer(_keyRoot, "Base", _baseSprite);
            _topImage = CreateKeyLayer(_keyRoot, "Top", _zKeySprite);
            rootGo.SetActive(false);
        }

        return true;
    }

    /// <summary>뒤로가기 버튼 위에 겹친 강조 이미지의 밝기와 크기를 주기적으로 갱신합니다.</summary>
    /// <param name="dt">프레임 경과 시간(초)입니다.</param>
    private void UpdateButtonPulse(float dt)
    {
        _pulse += dt;
        float wave = 0.5f - 0.5f * Mathf.Cos(_pulse * (2f * Mathf.PI / _pulseSeconds));
        _pulseImage.enabled = _undoButton.IsInteractable();

        var mouse = Mouse.current;
        bool hover = mouse != null && RectTransformUtility.RectangleContainsScreenPoint(
            _undoButton.image.rectTransform, mouse.position.ReadValue());
        float strength = hover ? 1f : wave;

        _pulseImage.transform.localScale = Vector3.one * Mathf.Lerp(1f, _pulseScale, strength);
        _pulseImage.color = new Color(1f, hover ? 1f : 0.87f, 0.32f, _brightness * (0.2f + 0.8f * strength));
    }

    /// <summary>UI 키캡 내부의 개별 스프라이트 레이어를 생성합니다.</summary>
    /// <param name="parent">키캡 루트 RectTransform입니다.</param>
    /// <param name="layerName">생성할 레이어 이름입니다.</param>
    /// <param name="sprite">적용할 스프라이트입니다.</param>
    /// <returns>생성된 Image 컴포넌트입니다.</returns>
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

    #endregion
}
