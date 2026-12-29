using UnityEngine;
using UnityEngine.Video;

/// <summary>배경 영상을 RenderTexture와 URP/Unlit Quad로 반복 재생하고 카메라 비율에 맞춰 빈틈없이 채웁니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(VideoPlayer))]
public sealed class BackgroundVideoController : MonoBehaviour
{
    #region Constants and Fields

    [Header("영상 및 출력 설정")]
    [Tooltip("재생할 배경 VideoClip입니다. 비워 두면 VideoPlayer에 지정된 클립을 사용합니다.")]
    [SerializeField] private VideoClip _videoClip;
    [Tooltip("영상을 출력할 RenderTexture 에셋입니다.")]
    [SerializeField] private RenderTexture _targetTexture;
    [Tooltip("RenderTexture 머티리얼이 적용된 배경 Quad의 MeshRenderer입니다.")]
    [SerializeField] private MeshRenderer _quadRenderer;
    [Tooltip("첫 프레임 준비 전까지 검은 화면 대신 표시할 기존 정지 배경 SpriteRenderer입니다.")]
    [SerializeField] private SpriteRenderer _fallbackBackground;

    [Header("화면 배치")]
    [Tooltip("기준이 되는 직교 카메라입니다. 비워 두면 Main Camera를 사용합니다.")]
    [SerializeField] private Camera _targetCamera;
    [Tooltip("배경 Quad의 월드 Z 좌표입니다. 큐브 3D 회전 범위(0~+2.5)보다 뒤에 두세요.")]
    [SerializeField] private float _depthZ = 5f;

    // 배경 반복 재생을 담당하는 VideoPlayer 컴포넌트입니다.
    private VideoPlayer _videoPlayer;
    // 카메라 크기나 화면 비율이 바뀔 때만 Quad 스케일을 갱신하기 위해 이전 값을 보관합니다.
    private float _lastOrthoSize = -1f;
    private float _lastAspect = -1f;
    private bool _frameShown;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>VideoPlayer를 일시정지와 무관한 무음 반복 RenderTexture 모드로 초기화합니다.</summary>
    private void Awake()
    {
        _videoPlayer = GetComponent<VideoPlayer>();
        _videoPlayer.source = VideoSource.VideoClip;
        if (_videoClip) _videoPlayer.clip = _videoClip;
        _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        if (_targetTexture) _videoPlayer.targetTexture = _targetTexture;
        _videoPlayer.playOnAwake = false;
        _videoPlayer.isLooping = true;
        _videoPlayer.skipOnDrop = true;
        _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        // 게임 일시정지나 Time.timeScale 변경 중에도 배경 영상이 자연스럽게 계속 재생되도록 합니다.
        _videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;

        if (_quadRenderer) _quadRenderer.enabled = false;
        if (_fallbackBackground) _fallbackBackground.enabled = true;
    }

    /// <summary>이벤트를 구독하고 영상 준비를 시작합니다.</summary>
    private void OnEnable()
    {
        _frameShown = false;
        FitQuadToCamera(force: true);
        if (!_videoPlayer || !_videoPlayer.clip || !_videoPlayer.targetTexture) return;

        _videoPlayer.prepareCompleted += OnVideoPrepared;
        _videoPlayer.frameReady += OnFirstFrameReady;
        _videoPlayer.errorReceived += OnVideoError;
        _videoPlayer.sendFrameReadyEvents = true;
        _videoPlayer.Prepare();
    }

    /// <summary>비활성화 시 이벤트 구독과 재생을 정리합니다.</summary>
    private void OnDisable()
    {
        if (!_videoPlayer) return;
        _videoPlayer.prepareCompleted -= OnVideoPrepared;
        _videoPlayer.frameReady -= OnFirstFrameReady;
        _videoPlayer.errorReceived -= OnVideoError;
        _videoPlayer.sendFrameReadyEvents = false;
        if (_videoPlayer.isPlaying) _videoPlayer.Stop();
    }

    /// <summary>창 크기나 화면 비율이 바뀔 때만 배경 Quad를 카메라 영역에 다시 맞춥니다.</summary>
    private void LateUpdate() => FitQuadToCamera(force: false);

    /// <summary>씬 종료 시 사용 중이던 RenderTexture의 GPU 메모리를 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_targetTexture && _targetTexture.IsCreated()) _targetTexture.Release();
    }

    #endregion

    #region Private Methods

    /// <summary>영상 디코더 준비가 끝나면 재생을 시작합니다.</summary>
    private void OnVideoPrepared(VideoPlayer source)
    {
        FitQuadToCamera(force: true);
        source.Play();
    }

    /// <summary>첫 영상 프레임이 RenderTexture에 기록된 순간 폴백 배경에서 영상 Quad로 전환합니다.</summary>
    private void OnFirstFrameReady(VideoPlayer source, long frameIndex)
    {
        if (_frameShown) return;
        _frameShown = true;
        source.frameReady -= OnFirstFrameReady;
        source.sendFrameReadyEvents = false;
        if (_quadRenderer) _quadRenderer.enabled = true;
        if (_fallbackBackground) _fallbackBackground.enabled = false;
    }

    /// <summary>영상 재생 오류가 발생하면 정지 배경 폴백을 유지하고 경고를 남깁니다.</summary>
    private void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogWarning($"배경 영상 재생 오류: {message}", this);
        if (_quadRenderer) _quadRenderer.enabled = false;
        if (_fallbackBackground) _fallbackBackground.enabled = true;
    }

    /// <summary>직교 카메라의 월드 크기에 맞춰 배경 Quad를 비율 왜곡 없이 Cover 방식으로 채웁니다.</summary>
    /// <param name="force">이전 크기와 같더라도 강제로 갱신할지 여부입니다.</param>
    private void FitQuadToCamera(bool force)
    {
        if (!_quadRenderer) return;
        var cam = _targetCamera ? _targetCamera : Camera.main;
        if (!cam || !cam.orthographic) return;

        float ortho = cam.orthographicSize;
        float aspect = cam.aspect;
        if (!force && Mathf.Approximately(ortho, _lastOrthoSize) && Mathf.Approximately(aspect, _lastAspect))
            return;

        _lastOrthoSize = ortho;
        _lastAspect = aspect;

        float camHeight = ortho * 2f;
        float camWidth = camHeight * aspect;
        float videoAspect = ResolveVideoAspect();
        float quadWidth;
        float quadHeight;
        if (aspect >= videoAspect)
        {
            quadWidth = camWidth;
            quadHeight = camWidth / videoAspect;
        }
        else
        {
            quadHeight = camHeight;
            quadWidth = camHeight * videoAspect;
        }

        var camPos = cam.transform.position;
        var t = _quadRenderer.transform;
        t.position = new Vector3(camPos.x, camPos.y, _depthZ);
        t.rotation = Quaternion.identity;
        t.localScale = new Vector3(quadWidth, quadHeight, 1f);
    }

    /// <summary>연결된 클립이나 RenderTexture의 종횡비를 구합니다.</summary>
    private float ResolveVideoAspect()
    {
        var clip = _videoPlayer && _videoPlayer.clip ? _videoPlayer.clip : _videoClip;
        if (clip && clip.width > 0 && clip.height > 0)
            return (float)clip.width / clip.height;
        if (_targetTexture && _targetTexture.width > 0 && _targetTexture.height > 0)
            return (float)_targetTexture.width / _targetTexture.height;
        return 16f / 9f;
    }

    #endregion
}
