using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// LoadingScene에서 랜덤 배경을 표시하고 대상 씬을 비동기 로드하며
/// Slider 진행률, NPC Hop_R 핸들 바운스 연출과 소프트 크로스페이드 전환을 제어합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LoadingSceneController : MonoBehaviour
{
    #region Constants and Fields

    // 직전 로딩에서 선택한 배경 인덱스를 기억해 연속 중복 노출을 방지합니다.
    private static int _lastBackgroundIndex = -1;

    [Header("UI 참조")]
    [Tooltip("Day / Sunset / Night 중 랜덤 스프라이트를 적용할 배경 Image입니다.")]
    [SerializeField] private Image _backgroundImage;
    [Tooltip("비동기 로딩 진행률(0~1)을 표시할 기본 Unity Slider입니다.")]
    [SerializeField] private Slider _loadingSlider;
    [Tooltip("화면 중앙 상단에 'LOADING' 문구를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _loadingText;

    [Header("랜덤 배경 설정")]
    [Tooltip("로딩 화면에서 랜덤으로 표시할 배경 스프라이트 목록(Day, Sunset, Night)입니다.")]
    [SerializeField] private Sprite[] _backgroundSprites;
    [Tooltip("체크하면 직전 로딩에서 표시된 배경을 연속으로 다시 뽑지 않습니다.")]
    [SerializeField] private bool _avoidRepeatBackground = true;

    [Header("슬라이더 핸들 NPC(Hop_R) 연출")]
    [Tooltip("NPC 스프라이트와 바운스 애니메이션을 적용할 슬라이더 Handle Image입니다.")]
    [SerializeField] private Image _handleImage;
    [Tooltip("로딩 대기 또는 완료 시 표시할 기본 핸들 스프라이트(Side_00)입니다.")]
    [SerializeField] private Sprite _defaultHandleSprite;
    [Tooltip("슬라이더가 증가하는 동안 순환 재생할 Hop_R 스프라이트 시퀀스(Side_00~Side_59)입니다.")]
    [SerializeField] private Sprite[] _hopSprites;
    [Tooltip("Hop_R 스프라이트 시퀀스의 초당 재생 프레임 수(FPS)입니다.")]
    [SerializeField, Min(1f)] private float _hopFps = 28f;
    [Tooltip("슬라이더 증가 중 NPC 핸들이 제자리에서 통통 튀는 수직 바운스 높이(px)입니다. 0이면 스프라이트만 재생합니다.")]
    [SerializeField, Min(0f)] private float _bounceHeight = 10f;
    [Tooltip("제자리 바운스의 초당 진동 횟수(Hz)입니다.")]
    [SerializeField, Min(0.1f)] private float _bounceFrequency = 3.5f;

    [Header("로딩 및 전환 연출 설정")]
    [Tooltip("빠른 로컬 로딩에서도 진행 바가 자연스럽게 보이도록 보장하는 최소 로딩 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float _minLoadingSeconds = 0.45f;
    [Tooltip("Slider 값이 목표 진행률을 따라가는 초당 보간 속도입니다.")]
    [SerializeField, Min(0.1f)] private float _sliderSmoothSpeed = 4f;
    [FormerlySerializedAs("_fadeInDuration")]
    [Tooltip("도착 씬 진입 시 로딩 화면 스냅샷이 서서히 투명해지는 크로스페이드 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float _crossFadeDuration = 0.45f;
    [Tooltip("LoadingScene을 에디터에서 단독 실행했을 때 이동할 기본 씬 이름입니다.")]
    [SerializeField] private string _fallbackSceneName = "TitleScene";

    // 바운스 오프셋 계산에 사용할 핸들의 기준 로컬 위치입니다.
    private Vector2 _handleBaseAnchoredPos;
    // 핸들 바운스 기준 위치가 캐시되었는지 여부입니다.
    private bool _hasHandleBasePos;
    // 슬라이더 증가 중 누적되는 NPC 애니메이션 경과 시간(초)입니다.
    private float _hopElapsed;

    #endregion

    #region Public Properties

    /// <summary>현재 Slider에 반영된 정규화 로딩 진행률(0~1)입니다.</summary>
    public float DisplayedProgress { get; private set; }

    /// <summary>현재 배경 Image에 적용된 스프라이트이며 참조가 없으면 null입니다.</summary>
    public Sprite ActiveBackgroundSprite => _backgroundImage ? _backgroundImage.sprite : null;

    /// <summary>현재 슬라이더 핸들 Image에 적용된 스프라이트이며 참조가 없으면 null입니다.</summary>
    public Sprite ActiveHandleSprite => _handleImage ? _handleImage.sprite : null;

    /// <summary>최소 로딩 시간(초)을 조회하거나 런타임에 조정합니다.</summary>
    public float MinLoadingSeconds
    {
        get => _minLoadingSeconds;
        set => _minLoadingSeconds = Mathf.Max(0f, value);
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>랜덤 배경과 초기 UI를 세팅한 뒤 예약된 대상 씬의 비동기 로드를 시작합니다.</summary>
    private void Start()
    {
        ApplyRandomBackground();
        InitializeUi();

        var transition = SceneTransitionManager.EnsureInstance();
        string targetScene = transition.ConsumePendingTargetScene();
        if (string.IsNullOrWhiteSpace(targetScene))
            targetScene = _fallbackSceneName;

        StartCoroutine(LoadTargetSceneRoutine(transition, targetScene));
    }

    #endregion

    #region Private Methods

    /// <summary>등록된 배경 스프라이트 목록 중 하나를 랜덤으로 선택해 BG Image에 적용합니다.</summary>
    private void ApplyRandomBackground()
    {
        if (!_backgroundImage || _backgroundSprites == null || _backgroundSprites.Length == 0)
            return;

        int validCount = 0;
        for (int i = 0; i < _backgroundSprites.Length; i++)
        {
            if (_backgroundSprites[i]) validCount++;
        }
        if (validCount == 0) return;

        int chosenIndex = ChooseBackgroundIndex(validCount);
        if (chosenIndex < 0) return;

        _lastBackgroundIndex = chosenIndex;
        _backgroundImage.sprite = _backgroundSprites[chosenIndex];
    }

    /// <summary>유효한 배경 목록에서 직전 배경 중복을 피한 랜덤 인덱스를 선택합니다.</summary>
    /// <param name="validCount">null이 아닌 배경 스프라이트 개수입니다.</param>
    /// <returns>선택된 _backgroundSprites 인덱스이며 후보가 없으면 -1입니다.</returns>
    private int ChooseBackgroundIndex(int validCount)
    {
        bool skipLast = _avoidRepeatBackground && validCount > 1 && _lastBackgroundIndex >= 0;
        int candidateCount = 0;

        for (int i = 0; i < _backgroundSprites.Length; i++)
        {
            if (!_backgroundSprites[i]) continue;
            if (skipLast && i == _lastBackgroundIndex) continue;
            candidateCount++;
        }

        if (candidateCount == 0) return -1;

        int pick = Random.Range(0, candidateCount);
        int seen = 0;
        for (int i = 0; i < _backgroundSprites.Length; i++)
        {
            if (!_backgroundSprites[i]) continue;
            if (skipLast && i == _lastBackgroundIndex) continue;
            if (seen == pick) return i;
            seen++;
        }

        return -1;
    }

    /// <summary>로딩 슬라이더, NPC 핸들과 문구를 초기 상태로 맞춥니다.</summary>
    private void InitializeUi()
    {
        DisplayedProgress = 0f;
        _hopElapsed = 0f;

        if (_loadingSlider)
        {
            _loadingSlider.minValue = 0f;
            _loadingSlider.maxValue = 1f;
            _loadingSlider.value = 0f;
            _loadingSlider.transition = Selectable.Transition.None;
            _loadingSlider.interactable = false;

            if (!_handleImage && _loadingSlider.handleRect)
                _handleImage = _loadingSlider.handleRect.GetComponent<Image>();
        }

        if (_handleImage)
        {
            _handleImage.preserveAspect = true;
            _handleBaseAnchoredPos = _handleImage.rectTransform.anchoredPosition;
            _hasHandleBasePos = true;
            ResetHandleToDefault();
        }

        if (_loadingText && string.IsNullOrWhiteSpace(_loadingText.text))
            _loadingText.text = "LOADING";
    }

    /// <summary>슬라이더 증가 중 NPC 핸들의 Hop_R 프레임 순환과 제자리 바운스를 갱신합니다.</summary>
    /// <param name="deltaTime">이번 프레임의 unscaled 경과 시간(초)입니다.</param>
    private void UpdateHandleHop(float deltaTime)
    {
        if (!_handleImage) return;

        _hopElapsed += deltaTime;

        if (_hopSprites != null && _hopSprites.Length > 0)
        {
            int frameIndex = Mathf.FloorToInt(_hopElapsed * _hopFps) % _hopSprites.Length;
            Sprite frameSprite = _hopSprites[frameIndex];
            if (frameSprite)
                _handleImage.sprite = frameSprite;
        }

        if (_hasHandleBasePos && _bounceHeight > 0.001f)
        {
            float yOffset = Mathf.Abs(Mathf.Sin(_hopElapsed * Mathf.PI * _bounceFrequency)) * _bounceHeight;
            _handleImage.rectTransform.anchoredPosition = new Vector2(
                _handleBaseAnchoredPos.x,
                _handleBaseAnchoredPos.y + yOffset);
        }
    }

    /// <summary>슬라이더 완료 시 NPC 핸들을 기본 스프라이트(Side_00)와 기준 높이로 복귀시킵니다.</summary>
    private void ResetHandleToDefault()
    {
        if (!_handleImage) return;

        Sprite idle = _defaultHandleSprite;
        if (!idle && _hopSprites != null && _hopSprites.Length > 0)
            idle = _hopSprites[0];
        if (idle)
            _handleImage.sprite = idle;

        if (_hasHandleBasePos)
            _handleImage.rectTransform.anchoredPosition = _handleBaseAnchoredPos;
    }

    /// <summary>대상 씬을 비동기 로드하고 슬라이더, NPC 바운스와 소프트 크로스페이드 전환을 순서대로 실행합니다.</summary>
    /// <param name="transition">전환 및 크로스페이드 오버레이를 담당하는 싱글톤입니다.</param>
    /// <param name="targetScene">비동기 로드할 대상 씬 이름입니다.</param>
    private IEnumerator LoadTargetSceneRoutine(SceneTransitionManager transition, string targetScene)
    {
        if (string.IsNullOrWhiteSpace(targetScene) || !Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogWarning($"'{targetScene}' 씬을 비동기 로드할 수 없습니다. Build Settings 등록을 확인하세요.", this);
            transition.CancelTransition();
            yield break;
        }

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetScene);
        if (loadOp == null)
        {
            Debug.LogWarning($"'{targetScene}' 씬의 비동기 로드 작업을 시작하지 못했습니다.", this);
            transition.CancelTransition();
            yield break;
        }

        loadOp.allowSceneActivation = false;
        float elapsed = 0f;

        while (true)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            // Unity 비동기 로드는 활성화 직전 progress가 0.9에서 멈추므로 0~1로 정규화합니다.
            float loadProgress = Mathf.Clamp01(loadOp.progress / 0.9f);
            float timeProgress = _minLoadingSeconds > 0.0001f
                ? Mathf.Clamp01(elapsed / _minLoadingSeconds)
                : 1f;
            float targetValue = Mathf.Min(loadProgress, timeProgress);

            DisplayedProgress = Mathf.MoveTowards(
                DisplayedProgress,
                targetValue,
                _sliderSmoothSpeed * dt);

            if (_loadingSlider)
                _loadingSlider.value = DisplayedProgress;

            UpdateHandleHop(dt);

            bool ready = loadOp.progress >= 0.9f
                && elapsed >= _minLoadingSeconds
                && DisplayedProgress >= 0.999f;

            if (ready) break;
            yield return null;
        }

        DisplayedProgress = 1f;
        if (_loadingSlider)
            _loadingSlider.value = 1f;
        ResetHandleToDefault();

        if (!transition) transition = SceneTransitionManager.EnsureInstance();
        yield return transition.CaptureSnapshotRoutine();
        transition.ArmArrivalCrossFade(targetScene, _crossFadeDuration);
        loadOp.allowSceneActivation = true;

        while (!loadOp.isDone)
            yield return null;
    }

    #endregion
}
