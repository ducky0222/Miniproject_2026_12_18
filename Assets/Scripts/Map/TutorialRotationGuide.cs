using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>원본 버튼의 색과 클릭 영역을 유지하며 회전 강조와 복귀 키를 그립니다.</summary>
public sealed class TutorialRotationGuide : MonoBehaviour
{
    #region Constants and Fields

    // 회전 안내에만 사용하는 삼각형 복제 이미지입니다.
    private readonly Image[] _lights = new Image[4];
    // 원래 버튼의 위치와 마우스 범위를 확인합니다.
    private readonly Button[] _buttons = new Button[4];
    // 복귀 키는 회전하는 면 바깥에서 한 번 만들어 재사용합니다.
    [SerializeField, Tooltip("가로형 SPACE 키 프리팹")] private TutorialKeycap _spacePrefab;
    // 버튼 강조의 최대 강도와 주기입니다.
    [SerializeField, Range(0f, 1f), Tooltip("회전 버튼 최대 발광량")] private float _brightness = 0.8f;
    [SerializeField, Range(1f, 1.5f), Tooltip("강조 삼각형의 최대 배율")] private float _pulseScale = 1.15f;
    [SerializeField, Min(0.1f), Tooltip("회전 강조 한 주기(초)")] private float _pulseSeconds = 1.2f;
    // 맵 중앙에서 계산하는 복귀 키 크기와 위치입니다.
    [SerializeField, Tooltip("SPACE 키의 가로와 세로 크기(타일)")] private Vector2 _size = new(2.2f, 0.6f);
    [SerializeField, Tooltip("맵 중앙 기준 세로 위치(타일)")] private float _offsetY = -1.8f;
    [SerializeField, Min(0.4f), Tooltip("SPACE 시범 간격(초)")] private float _interval = 1.2f;
    [SerializeField, Min(0.01f), Tooltip("SPACE 소멸 시간(초)")] private float _fadeSeconds = 0.25f;
    // 현재 표시와 재생 시간을 보존해 일시정지 후 이어서 그립니다.
    private TutorialKeycap _space;
    private float _pulse, _age, _exit;

    #endregion

    #region Methods

    /// <summary>첫 안내 때만 입력을 받지 않는 강조 이미지를 버튼에 겹칩니다.</summary>
    /// <param name="preview">실제 회전 버튼을 관리하는 컨트롤러입니다.</param>
    internal void Pulse(CubePreviewController preview)
    {
        _pulse += Time.deltaTime;
        float wave = 0.5f - 0.5f * Mathf.Cos(_pulse * (2f * Mathf.PI / _pulseSeconds));
        for (int i = 0; i < _lights.Length; i++)
        {
            if (!_lights[i])
            {
                var button = preview.GetRotationButton((CubeEdge)i);
                if (!button || !button.image) continue;
                _buttons[i] = button;
                var node = new GameObject("TutorialPulse", typeof(RectTransform), typeof(Image));
                node.transform.SetParent(button.image.transform, false);
                var image = _lights[i] = node.GetComponent<Image>();
                image.raycastTarget = false;
                image.sprite = button.image.sprite;
                image.preserveAspect = button.image.preserveAspect;
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.sizeDelta = Vector2.zero;
                var glow = node.AddComponent<Outline>();
                glow.effectDistance = new Vector2(4f, 4f);
                glow.effectColor = new Color(1f, 0.8f, 0.2f, 0.5f);
            }
            var light = _lights[i];
            light.enabled = _buttons[i].IsInteractable();
            var mouse = Mouse.current;
            bool hover = mouse != null && RectTransformUtility.RectangleContainsScreenPoint(
                _buttons[i].image.rectTransform, mouse.position.ReadValue());
            float strength = hover ? 1f : wave;
            light.transform.localScale = Vector3.one * Mathf.Lerp(1f, _pulseScale, strength);
            light.color = new Color(1f, hover ? 1f : 0.87f, 0.32f, _brightness * (0.2f + 0.8f * strength));
        }
    }

    /// <summary>안내 단계 전환 또는 중단 시 원본 버튼과 화면만 남깁니다.</summary>
    internal void Hide()
    {
        foreach (var light in _lights)
            if (light) light.enabled = false;
        if (_space) _space.gameObject.SetActive(false);
    }

    /// <summary>새 배치나 복귀 시범 시작 전에 시간을 초기화합니다.</summary>
    internal void ResetVisuals()
    {
        Hide();
        _pulse = _age = _exit = 0f;
    }

    /// <summary>아래에서 나타난 키를 시범 재생하고 복귀 요청 즉시 누릅니다.</summary>
    /// <param name="returning">복귀를 예약했거나 시작한 경우 참입니다.</param>
    /// <returns>복귀 키가 완전히 사라지면 참입니다.</returns>
    internal bool DrawSpace(bool returning)
    {
        if (!_space) _space = Instantiate(_spacePrefab, transform);
        if (!_space.gameObject.activeSelf) _space.gameObject.SetActive(true);
        _age += Time.deltaTime;
        if (returning) _exit += Time.deltaTime;
        float fade = Mathf.SmoothStep(0f, 1f, (_exit - 0.1f) / _fadeSeconds);
        float enter = returning ? 1f : Mathf.SmoothStep(0f, 1f, _age / 0.3f);
        float t = (_age - 0.45f) % _interval;
        float press = returning ? 1f : Mathf.Clamp01(Mathf.Min(t / 0.1f, (0.37f - t) / 0.15f));
        float scale = (0.8f + 0.2f * enter) * (1f - fade * 0.3f);
        _space.Draw(scale, enter * (1f - fade), press, 0.5f + 0.2f * Mathf.Sin(_age * 5f));
        _space.transform.localScale = new Vector3(scale * _size.x / 2.83333f, scale * _size.y / 0.77f, 1f);
        _space.transform.localPosition = Vector3.up * (_offsetY - 0.22f * (1f - enter));
        return fade >= 1f;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>비활성화 중에는 자식 표시도 숨깁니다.</summary>
    private void OnDisable() => Hide();

    /// <summary>다른 오브젝트에 붙인 표시까지 정리합니다.</summary>
    private void OnDestroy()
    {
        foreach (var light in _lights)
            if (light) Destroy(light.gameObject);
        if (_space) Destroy(_space.gameObject);
    }

    #endregion
}
