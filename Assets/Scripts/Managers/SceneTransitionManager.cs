using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Utilities;

/// <summary>
/// 메인 흐름 씬 간 비동기 로딩 전환과 도착 씬의 소프트 크로스페이드 입장 연출을 관리하는 싱글톤입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SceneTransitionManager : SingletonDontDestroy<SceneTransitionManager>
{
    #region Constants and Fields

    /// <summary>비동기 로딩 화면으로 사용하는 씬 이름입니다.</summary>
    public const string LoadingSceneName = "LoadingScene";

    // 크로스페이드 오버레이가 모든 UI 위에 표시되도록 높은 정렬 순서를 사용합니다.
    private const int OverlaySortingOrder = 9999;
    // 헤드리스 등 스크린 캡처 불가 환경에서 사용할 딥 네이비 폴백 색상입니다.
    private static readonly Color FallbackOverlayColor = new(0.05f, 0.07f, 0.13f, 1f);

    // 다음 LoadingScene에서 비동기 로드할 대상 씬 이름입니다.
    private string _pendingTargetScene;
    // 현재 로딩 씬 전환이 진행 중인지 여부입니다.
    private bool _isTransitioning;
    // 도착 씬이 활성화되었을 때 크로스페이드를 실행할 대상 씬 이름입니다.
    private string _armedArrivalScene;
    // 도착 씬 입장 연출에 사용할 크로스페이드 시간(초)입니다.
    private float _armedCrossFadeDuration = 0.45f;

    // 최상위 오버레이 Canvas 및 스냅샷 RawImage 참조입니다.
    private Canvas _overlayCanvas;
    private RawImage _snapshotImage;
    private Texture2D _snapshotTexture;
    private Coroutine _activeOverlayRoutine;

    #endregion

    #region Public Properties

    /// <summary>로딩 씬으로의 전환이 진행 중이면 true입니다.</summary>
    public bool IsTransitioning => _isTransitioning;

    /// <summary>LoadingScene이 다음에 비동기 로드할 대상 씬 이름이며 예약이 없으면 null입니다.</summary>
    public string PendingTargetScene => _pendingTargetScene;

    /// <summary>크로스페이드 오버레이 캔버스가 현재 화면에 활성화되어 있으면 true입니다.</summary>
    public bool IsOverlayActive => _overlayCanvas && _overlayCanvas.gameObject.activeSelf;

    #endregion

    #region SingletonDontDestroy Methods

    /// <summary>싱글톤 등록 직후 최상위 크로스페이드 오버레이를 생성하고 씬 로드 이벤트를 구독합니다.</summary>
    protected override void OnAwake()
    {
        EnsureOverlay();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>인스턴스 파괴 시 씬 이벤트 구독을 해제하고 캡처 텍스처를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        ReleaseSnapshot();
    }

    #endregion

    #region Public Methods

    /// <summary>활성 SceneTransitionManager 인스턴스를 반환하고 없으면 즉시 생성합니다.</summary>
    /// <returns>씬 전환을 처리할 싱글톤 인스턴스입니다.</returns>
    public static SceneTransitionManager EnsureInstance()
    {
        if (Instance) return Instance;
        var root = new GameObject("SceneTransitionManager");
        return root.AddComponent<SceneTransitionManager>();
    }

    /// <summary>지정한 대상 씬으로 LoadingScene을 경유하는 비동기 전환을 시작합니다.</summary>
    /// <param name="targetSceneName">최종 도착할 씬 이름입니다.</param>
    /// <returns>전환 요청을 정상 접수했으면 true, 대상이 없거나 이미 전환 중이면 false입니다.</returns>
    public static bool TryLoad(string targetSceneName)
    {
        if (string.IsNullOrWhiteSpace(targetSceneName)) return false;
        if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.LogWarning($"'{targetSceneName}' 씬이 Build Settings에 등록되지 않았습니다.");
            return false;
        }

        var manager = EnsureInstance();
        return manager.BeginTransition(targetSceneName);
    }

    /// <summary>예약된 대상 씬 이름을 꺼내고 내부 예약 상태를 비웁니다.</summary>
    /// <returns>예약된 대상 씬 이름이며 예약이 없으면 null입니다.</returns>
    public string ConsumePendingTargetScene()
    {
        string target = _pendingTargetScene;
        _pendingTargetScene = null;
        return target;
    }

    /// <summary>로딩 실패 등 예외 상황에서 진행 중인 전환 상태와 오버레이를 안전하게 정리합니다.</summary>
    public void CancelTransition()
    {
        if (_activeOverlayRoutine != null)
        {
            StopCoroutine(_activeOverlayRoutine);
            _activeOverlayRoutine = null;
        }
        _pendingTargetScene = null;
        _armedArrivalScene = null;
        _isTransitioning = false;
        HideOverlay();
        ReleaseSnapshot();
    }

    #endregion

    #region Internal Methods

    /// <summary>도착 씬 활성화 직전 현재 로딩 화면을 1프레임 캡처해 크로스페이드 오버레이에 올립니다.</summary>
    internal IEnumerator CaptureSnapshotRoutine()
    {
        EnsureOverlay();
        if (_activeOverlayRoutine != null)
        {
            StopCoroutine(_activeOverlayRoutine);
            _activeOverlayRoutine = null;
        }

        // 오버레이가 찍히지 않도록 숨긴 뒤 프레임 렌더링 완료 시점에 화면을 캡처합니다.
        HideOverlay();
        ReleaseSnapshot();
        yield return new WaitForEndOfFrame();

        Texture2D captured = null;
        try
        {
            captured = ScreenCapture.CaptureScreenshotAsTexture();
        }
        catch (System.Exception)
        {
            captured = null;
        }

        if (captured)
        {
            _snapshotTexture = captured;
            _snapshotImage.texture = _snapshotTexture;
            _snapshotImage.color = Color.white;
        }
        else
        {
            _snapshotImage.texture = null;
            _snapshotImage.color = FallbackOverlayColor;
        }

        ShowOverlay(blockRaycasts: false);
    }

    /// <summary>지정한 도착 씬이 활성화되는 순간 소프트 크로스페이드 연출이 시작되도록 예약합니다.</summary>
    /// <param name="targetSceneName">연출을 재생할 도착 씬 이름입니다.</param>
    /// <param name="crossFadeDuration">로딩 스냅샷이 서서히 투명해지는 시간(초)입니다.</param>
    internal void ArmArrivalCrossFade(string targetSceneName, float crossFadeDuration)
    {
        _armedArrivalScene = targetSceneName;
        _armedCrossFadeDuration = Mathf.Max(0f, crossFadeDuration);
    }

    #endregion

    #region Private Methods

    /// <summary>전환 중복을 차단하고 LoadingScene으로 진입합니다.</summary>
    /// <param name="targetSceneName">최종 도착할 씬 이름입니다.</param>
    /// <returns>전환을 시작했으면 true입니다.</returns>
    private bool BeginTransition(string targetSceneName)
    {
        if (_isTransitioning) return false;

        // LoadingScene이 Build Settings에 없는 특수 환경에서는 직접 전환으로 안전하게 폴백합니다.
        if (!Application.CanStreamedLevelBeLoaded(LoadingSceneName))
        {
            Debug.LogWarning($"'{LoadingSceneName}' 씬이 Build Settings에 등록되지 않아 '{targetSceneName}' 씬으로 직접 이동합니다.", this);
            SceneManager.LoadScene(targetSceneName);
            return true;
        }

        if (_activeOverlayRoutine != null)
        {
            StopCoroutine(_activeOverlayRoutine);
            _activeOverlayRoutine = null;
        }
        HideOverlay();
        ReleaseSnapshot();

        _isTransitioning = true;
        _pendingTargetScene = targetSceneName;
        _armedArrivalScene = null;
        SceneManager.LoadScene(LoadingSceneName);
        return true;
    }

    /// <summary>도착 씬 로드가 완료되면 예약된 소프트 크로스페이드 페이드인을 재생합니다.</summary>
    /// <param name="scene">방금 활성화된 씬입니다.</param>
    /// <param name="mode">씬 로드 모드입니다.</param>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (string.IsNullOrEmpty(_armedArrivalScene)) return;
        if (!string.Equals(scene.name, _armedArrivalScene, System.StringComparison.Ordinal)) return;

        _armedArrivalScene = null;
        // 도착 씬이 이미 활성화되었으므로 크로스페이드 도중에도 새 전환 요청을 받을 수 있도록 잠금을 해제합니다.
        _isTransitioning = false;
        if (_activeOverlayRoutine != null)
            StopCoroutine(_activeOverlayRoutine);
        _activeOverlayRoutine = StartCoroutine(PlayCrossFadeInRoutine(_armedCrossFadeDuration));
    }

    /// <summary>캡처한 로딩 화면 스냅샷을 서서히 투명하게 녹여 도착 씬을 자연스럽게 드러냅니다.</summary>
    /// <param name="duration">크로스페이드 소요 시간(초)입니다.</param>
    private IEnumerator PlayCrossFadeInRoutine(float duration)
    {
        EnsureOverlay();
        ShowOverlay(blockRaycasts: false);
        Color baseColor = _snapshotTexture ? Color.white : FallbackOverlayColor;
        SetSnapshotAlpha(baseColor, 1f);

        // 도착 씬의 첫 프레임이 안정적으로 그려진 뒤 크로스페이드를 시작합니다.
        yield return null;

        if (duration > 0.0001f)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = 1f - SmoothStep01(t);
                SetSnapshotAlpha(baseColor, alpha);
                yield return null;
            }
        }

        SetSnapshotAlpha(baseColor, 0f);
        HideOverlay();
        ReleaseSnapshot();
        _activeOverlayRoutine = null;
    }

    /// <summary>최상위 오버레이 Canvas와 스냅샷 RawImage가 없으면 생성합니다.</summary>
    private void EnsureOverlay()
    {
        if (_overlayCanvas && _snapshotImage) return;

        var canvasGo = new GameObject("TransitionCrossFadeCanvas");
        canvasGo.transform.SetParent(transform, false);

        _overlayCanvas = canvasGo.AddComponent<Canvas>();
        _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlayCanvas.sortingOrder = OverlaySortingOrder;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var imageGo = new GameObject("CrossFadeSnapshot");
        imageGo.transform.SetParent(canvasGo.transform, false);
        var rect = imageGo.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _snapshotImage = imageGo.AddComponent<RawImage>();
        _snapshotImage.color = new Color(1f, 1f, 1f, 0f);
        _snapshotImage.raycastTarget = false;

        canvasGo.SetActive(false);
    }

    /// <summary>오버레이 캔버스를 활성화하고 클릭 차단 여부를 설정합니다.</summary>
    /// <param name="blockRaycasts">연출 중 하위 UI 클릭을 막을지 여부입니다.</param>
    private void ShowOverlay(bool blockRaycasts)
    {
        if (_overlayCanvas) _overlayCanvas.gameObject.SetActive(true);
        if (_snapshotImage) _snapshotImage.raycastTarget = blockRaycasts;
    }

    /// <summary>오버레이 캔버스를 비활성화하고 입력 차단을 해제합니다.</summary>
    private void HideOverlay()
    {
        if (_snapshotImage) _snapshotImage.raycastTarget = false;
        if (_overlayCanvas) _overlayCanvas.gameObject.SetActive(false);
    }

    /// <summary>스냅샷 RawImage의 알파 값을 갱신합니다.</summary>
    /// <param name="baseColor">기본 틴트 색상입니다.</param>
    /// <param name="alpha">적용할 알파(0~1)입니다.</param>
    private void SetSnapshotAlpha(Color baseColor, float alpha)
    {
        if (!_snapshotImage) return;
        _snapshotImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
    }

    /// <summary>캡처한 런타임 Texture2D를 즉시 해제해 메모리 누수를 방지합니다.</summary>
    private void ReleaseSnapshot()
    {
        if (_snapshotImage) _snapshotImage.texture = null;
        if (_snapshotTexture)
        {
            Destroy(_snapshotTexture);
            _snapshotTexture = null;
        }
    }

    /// <summary>0~1 입력에 부드러운 3차 보간(SmoothStep)을 적용합니다.</summary>
    /// <param name="t">0~1 범위 진행률입니다.</param>
    /// <returns>부드럽게 보간된 0~1 값입니다.</returns>
    private static float SmoothStep01(float t)
    {
        float clamped = Mathf.Clamp01(t);
        return clamped * clamped * (3f - 2f * clamped);
    }

    #endregion
}
