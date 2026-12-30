using UnityEngine;

/// <summary>물웅덩이 위와 북쪽 인접 물가에서 플레이어 스프라이트 수면 반사, 수면 파문 및 물방울을 연출합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class PlayerWaterReflection : MonoBehaviour
{
    #region Constants and Fields

    // 셰이더 파라미터 조회 비용을 줄이기 위한 프로퍼티 ID입니다.
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");
    private static readonly int WaveFrequencyId = Shader.PropertyToID("_WaveFrequency");
    private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");
    private static readonly int FadeStartId = Shader.PropertyToID("_FadeStart");
    private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");
    private static readonly int BottomAlphaId = Shader.PropertyToID("_BottomAlpha");
    private static readonly int WaterTimeId = Shader.PropertyToID("_WaterTime");

    // 코드 생성 프로시저럴 파문 링과 물방울 입자 텍스처 해상도입니다.
    private const int EffectTextureSize = 64;
    private const int RipplePoolCount = 3;
    private const string DefaultMaterialPath = "Effects/PlayerWaterReflectionMat";
    private const string DefaultShaderName = "Custom/2D/SpriteWaterReflection";

    private static Texture2D _sharedRingTexture;
    private static Sprite _sharedRingSprite;
    private static Texture2D _sharedDotTexture;

    [Header("리플렉션 외형")]
    [Tooltip("수면 반사에 사용할 커스텀 머티리얼입니다. 비워 두면 Resources/Effects/PlayerWaterReflectionMat를 자동 로드합니다.")]
    [SerializeField] private Material _reflectionMaterial;
    [Tooltip("수면 반사의 물빛 색상과 최대 불투명도입니다.")]
    [SerializeField] private Color _reflectionColor = new(0.72f, 0.92f, 1.0f, 0.56f);
    [Tooltip("물웅덩이(0) 위, 플레이어(2) 아래에 놓일 반사 sortingOrder입니다.")]
    [SerializeField] private int _reflectionSortingOrder = 1;
    [Tooltip("수면 일렁임 가로 UV 왜곡 강도입니다.")]
    [SerializeField, Range(0f, 0.05f)] private float _waveAmplitude = 0.014f;
    [Tooltip("수면 파동의 세로 주름 빈도입니다.")]
    [SerializeField, Range(1f, 60f)] private float _waveFrequency = 22f;
    [Tooltip("수면 파동이 흐르는 속도입니다.")]
    [SerializeField, Range(0f, 15f)] private float _waveSpeed = 3.2f;
    [Tooltip("세로 페이드가 시작되는 원본 UV Y 위치(발쪽)입니다.")]
    [SerializeField, Range(0f, 1f)] private float _fadeStart = 0.14f;
    [Tooltip("세로 페이드가 끝나는 원본 UV Y 위치(머리쪽)입니다.")]
    [SerializeField, Range(0f, 1f)] private float _fadeEnd = 0.92f;
    [Tooltip("반사 하단(머리쪽)의 최소 불투명도 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _bottomAlpha = 0.16f;

    [Header("리플렉션 배치")]
    [Tooltip("플레이어 스프라이트 중심에서 발끝까지의 거리(유닛)입니다.")]
    [SerializeField, Min(0.05f)] private float _footOffset = 0.39f;
    [Tooltip("단독 1×1 물웅덩이 위에 서 있을 때 반사의 세로 압축 비율입니다.")]
    [SerializeField, Range(0.25f, 1.0f)] private float _onPuddleScaleY = 0.42f;
    [Tooltip("단독 물웅덩이 위에서 바닥 중심 기준 반사 발끝이 시작되는 하단 오프셋입니다.")]
    [SerializeField, Range(0f, 0.5f)] private float _onPuddleAnchorY = 0.17f;
    [Tooltip("북쪽 물가 또는 세로로 이어진 물웅덩이에서 전신 반사의 세로 비율입니다.")]
    [SerializeField, Range(0.35f, 1.1f)] private float _shoreScaleY = 0.84f;
    [Tooltip("물가에서 바닥 중심 기준 전신 반사 발끝이 시작되는 하단 오프셋입니다.")]
    [SerializeField, Range(0.2f, 0.6f)] private float _shoreAnchorY = 0.41f;
    [Tooltip("부유 높이에 비례해 반사가 수면 아래로 멀어지는 비율입니다.")]
    [SerializeField, Range(0f, 1.5f)] private float _liftMirrorFactor = 0.22f;
    [Tooltip("단독 물웅덩이와 물가 반사 비율 사이를 부드럽게 전환하는 감쇠 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _layoutSmoothTime = 0.05f;

    [Header("수면 파문 (Ripple)")]
    [Tooltip("물웅덩이 수면 파문 링의 색상과 진입 시 최대 불투명도입니다.")]
    [SerializeField] private Color _rippleColor = new(0.90f, 0.99f, 1.0f, 0.80f);
    [Tooltip("물웅덩이 진입 시 퍼지는 파문의 지속 시간(초)입니다.")]
    [SerializeField, Min(0.1f)] private float _entryRippleDuration = 0.65f;
    [Tooltip("진입 파문의 시작 크기(가로·세로 비율 적용 전 지름)입니다.")]
    [SerializeField, Min(0.05f)] private float _entryRippleStartSize = 0.20f;
    [Tooltip("진입 파문의 최대 크기입니다.")]
    [SerializeField, Min(0.1f)] private float _entryRippleEndSize = 0.82f;
    [Tooltip("물웅덩이 위 체류 중 잔잔한 파문이 반복되는 간격(초)입니다.")]
    [SerializeField, Min(0.2f)] private float _ambientRippleInterval = 1.15f;
    [Tooltip("체류 파문의 지속 시간(초)입니다.")]
    [SerializeField, Min(0.1f)] private float _ambientRippleDuration = 0.95f;
    [Tooltip("체류 파문의 최대 크기입니다.")]
    [SerializeField, Min(0.1f)] private float _ambientRippleEndSize = 0.62f;
    [Tooltip("체류 파문의 불투명도 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _ambientRippleAlpha = 0.38f;
    [Tooltip("탑다운 원근감을 위한 파문 타원의 세로 비율입니다.")]
    [SerializeField, Range(0.3f, 1f)] private float _rippleAspectY = 0.52f;
    [Tooltip("파문이 생성되는 논리 바닥 중심 기준 세로 오프셋입니다.")]
    [SerializeField] private float _rippleOffsetY = -0.34f;

    [Header("물방울 파티클")]
    [Tooltip("물웅덩이 진입 시 튀는 작은 물방울의 색상입니다.")]
    [SerializeField] private Color _dropletColor = new(0.76f, 0.96f, 1.0f, 0.88f);
    [Tooltip("물웅덩이 진입 시 방출할 물방울 개수입니다.")]
    [SerializeField, Range(0, 20)] private int _entryDropletCount = 6;
    [Tooltip("물방울 파티클이 방출되는 논리 바닥 기준 세로 오프셋입니다.")]
    [SerializeField] private float _dropletOffsetY = -0.30f;

    private struct RippleInstance
    {
        public SpriteRenderer Renderer;
        public Transform Transform;
        public Vector3 WorldPos;
        public float Elapsed;
        public float Duration;
        public float StartSize;
        public float EndSize;
        public float PeakAlpha;
        public bool Active;
    }

    // 실시간 스프라이트를 복제할 플레이어 본체 렌더러와 부유 컴포넌트입니다.
    private SpriteRenderer _parentRenderer;
    private PlayerTrapFeedback _feedback;
    // 수면 반사 자식 렌더러와 인스턴스 전용 머티리얼입니다.
    private SpriteRenderer _reflectionRenderer;
    private Transform _reflectionTransform;
    private Material _runtimeMaterial;
    // 수면 파문 풀과 물방울 파티클 시스템입니다.
    private RippleInstance[] _ripples;
    private int _nextRipple;
    private ParticleSystem _droplets;
    private Transform _dropletTransform;
    private Material _dropletMaterial;

    // 현재 물웅덩이 및 북쪽 물가 상태입니다.
    private bool _active;
    private bool _onPuddle;
    private bool _southIsPuddle;
    private float _stepAlpha = 1f;
    private float _stepScale = 1f;
    private bool _paused;
    private float _waterTime;
    private float _ambientTimer;
    private float _currentScaleY;
    private float _currentAnchorY;
    private bool _layoutInitialized;

    #endregion

    #region Public Properties

    /// <summary>현재 수면 반사 렌더러가 화면에 활성화되어 있으면 true입니다.</summary>
    internal bool IsReflectionVisible => _reflectionRenderer && _reflectionRenderer.enabled;

    /// <summary>현재 플레이어가 물웅덩이 위에 서 있으면 true입니다.</summary>
    internal bool IsOnPuddle => _active && _onPuddle;

    /// <summary>현재 플레이어 화면 아래 인접 칸이 물웅덩이이면 true입니다.</summary>
    internal bool HasSouthPuddle => _active && _southIsPuddle;

    /// <summary>일시정지 상태로 물결 시간·파문·파티클이 멈춰 있으면 true입니다.</summary>
    internal bool IsPaused => _paused;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>플레이어 렌더러를 캐싱하고 반사·파문·물방울 자식 오브젝트를 생성합니다.</summary>
    private void Awake()
    {
        _parentRenderer = GetComponent<SpriteRenderer>();
        _feedback = GetComponent<PlayerTrapFeedback>();
        EnsureReflection();
        EnsureRipples();
        EnsureDroplets();
    }

    /// <summary>플레이어가 비활성화되면 반사와 파문도 함께 숨깁니다.</summary>
    private void OnDisable()
    {
        if (_reflectionRenderer) _reflectionRenderer.enabled = false;
        ClearRipples();
        if (_droplets) _droplets.Clear(true);
    }

    /// <summary>부유 위치와 스프라이트 애니메이션 갱신 직후 반사·파문·물방울을 동기화합니다.</summary>
    private void LateUpdate()
    {
        if (!_parentRenderer) return;
        if (!_paused)
        {
            _waterTime += Time.deltaTime;
            TickRipples(Time.deltaTime);
            TickAmbientRipple(Time.deltaTime);
        }
        SyncReflection();
    }

    /// <summary>런타임에 생성한 자식 오브젝트와 인스턴스 머티리얼만 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_runtimeMaterial) Destroy(_runtimeMaterial);
        if (_dropletMaterial) Destroy(_dropletMaterial);
        if (_reflectionRenderer) Destroy(_reflectionRenderer.gameObject);
        if (_ripples != null)
        {
            for (int i = 0; i < _ripples.Length; i++)
                if (_ripples[i].Renderer) Destroy(_ripples[i].Renderer.gameObject);
        }
        if (_droplets) Destroy(_droplets.gameObject);
    }

    #endregion

    #region Internal Methods

    /// <summary>현재 칸과 화면 아래 인접 칸의 물웅덩이 상태를 반영합니다.</summary>
    /// <param name="onPuddle">플레이어가 물웅덩이 위에 있으면 true입니다.</param>
    /// <param name="southIsPuddle">같은 면의 화면 아래 인접 칸이 물웅덩이이면 true입니다.</param>
    /// <param name="active">플레이어가 화면에 표시되고 반사를 허용하는 단계이면 true입니다.</param>
    /// <param name="triggerEntry">물웅덩이 진입 연출(파문·물방울)을 허용할지 여부입니다. 보드 초기 배치·복구에서는 false입니다.</param>
    internal void SetState(bool onPuddle, bool southIsPuddle, bool active, bool triggerEntry)
    {
        bool wasOnPuddle = _active && _onPuddle;
        _active = active;
        _onPuddle = active && onPuddle;
        _southIsPuddle = active && southIsPuddle;
        _stepAlpha = 1f;
        _stepScale = 1f;

        if (!_active || (!_onPuddle && !_southIsPuddle))
        {
            _ambientTimer = 0f;
            SyncReflection();
            return;
        }

        if (_onPuddle && !wasOnPuddle)
        {
            _ambientTimer = _ambientRippleInterval * 0.65f;
            if (triggerEntry && !_paused) TriggerPuddleEntry();
        }
        else if (!_onPuddle)
        {
            _ambientTimer = 0f;
        }

        SyncReflection();
    }

    /// <summary>한 칸 이동 및 면 회전 중 물웅덩이 연속성과 큐브 축소 배율에 맞춰 반사를 갱신합니다.</summary>
    /// <param name="anyPuddleNear">출발 또는 도착 칸이 물웅덩이이거나 아래 칸이 물웅덩이이면 true입니다.</param>
    /// <param name="hasFullShoreContext">전신 반사 비율을 사용할 상황이면 true입니다.</param>
    /// <param name="alphaMultiplier">면 전환 중 부드러운 페이드에 곱할 0~1 불투명도 비율입니다.</param>
    /// <param name="scaleMultiplier">면 회전 축소에 맞춰 반사 크기와 오프셋에 곱할 배율입니다.</param>
    internal void SetStepState(bool anyPuddleNear, bool hasFullShoreContext,
        float alphaMultiplier = 1f, float scaleMultiplier = 1f)
    {
        _stepAlpha = Mathf.Clamp01(alphaMultiplier);
        _stepScale = Mathf.Max(0.01f, scaleMultiplier);
        _active = anyPuddleNear && _stepAlpha > 0.01f;
        _onPuddle = _active && !hasFullShoreContext;
        _southIsPuddle = _active && hasFullShoreContext;
        SyncReflection();
    }

    /// <summary>보드 교체, 화면 회전 프리뷰, 넉백, 관찰 전환 시 반사와 잔여 파문·물방울을 즉시 정리합니다.</summary>
    /// <param name="clearEffects">파문과 물방울 입자도 즉시 지울지 여부입니다.</param>
    internal void SuppressImmediate(bool clearEffects = true)
    {
        _active = false;
        _onPuddle = false;
        _southIsPuddle = false;
        _stepAlpha = 1f;
        _stepScale = 1f;
        _ambientTimer = 0f;
        _layoutInitialized = false;
        if (_reflectionRenderer) _reflectionRenderer.enabled = false;
        if (clearEffects)
        {
            ClearRipples();
            if (_droplets) _droplets.Clear(true);
        }
    }

    /// <summary>일시정지 또는 팝업 동결 시 수면 파동, 파문 및 물방울 파티클을 함께 멈추거나 재개합니다.</summary>
    /// <param name="paused">정지하려면 true, 재개하려면 false입니다.</param>
    internal void SetPaused(bool paused)
    {
        if (_paused == paused) return;
        _paused = paused;
        if (!_droplets) return;
        if (paused) _droplets.Pause(true);
        else _droplets.Play(true);
    }

    #endregion

    #region Private Methods

    /// <summary>도메인 재로드 비활성 환경에서도 공유 프로시저럴 텍스처 참조를 초기화합니다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAssets()
    {
        _sharedRingSprite = null;
        _sharedRingTexture = null;
        _sharedDotTexture = null;
    }

    /// <summary>플레이어 스프라이트를 반전 렌더링할 자식 SpriteRenderer와 전용 머티리얼을 생성합니다.</summary>
    private void EnsureReflection()
    {
        if (_reflectionRenderer) return;

        var obj = new GameObject("WaterReflection");
        obj.layer = gameObject.layer;
        _reflectionTransform = obj.transform;
        _reflectionTransform.SetParent(transform, false);

        _reflectionRenderer = obj.AddComponent<SpriteRenderer>();
        _reflectionRenderer.flipY = true;
        _reflectionRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        _reflectionRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
        _reflectionRenderer.sortingOrder = _reflectionSortingOrder;
        _reflectionRenderer.enabled = false;

        Material template = _reflectionMaterial;
        if (!template) template = Resources.Load<Material>(DefaultMaterialPath);
        if (template)
        {
            _runtimeMaterial = new Material(template) { hideFlags = HideFlags.HideAndDontSave };
        }
        else
        {
            var shader = Shader.Find(DefaultShaderName);
            if (shader)
                _runtimeMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        _reflectionRenderer.sharedMaterial = _runtimeMaterial ? _runtimeMaterial : _parentRenderer.sharedMaterial;
    }

    /// <summary>물웅덩이 수면 파문 링 풀을 한 번만 생성합니다.</summary>
    private void EnsureRipples()
    {
        if (_ripples != null) return;
        _ripples = new RippleInstance[RipplePoolCount];
        var sprite = ResolveRingSprite();
        for (int i = 0; i < RipplePoolCount; i++)
        {
            var obj = new GameObject($"WaterRipple_{i}");
            obj.layer = gameObject.layer;
            var t = obj.transform;
            t.SetParent(transform, false);

            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = _parentRenderer.sharedMaterial;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            sr.sortingLayerID = _parentRenderer.sortingLayerID;
            sr.sortingOrder = _reflectionSortingOrder;
            sr.enabled = false;

            _ripples[i] = new RippleInstance { Renderer = sr, Transform = t };
        }
    }

    /// <summary>물웅덩이 진입 시 작은 물방울이 튀는 월드 공간 ParticleSystem을 코드로 구성합니다.</summary>
    private void EnsureDroplets()
    {
        if (_droplets) return;

        var obj = new GameObject("WaterDroplets");
        obj.layer = gameObject.layer;
        _dropletTransform = obj.transform;
        _dropletTransform.SetParent(transform, false);

        _droplets = obj.AddComponent<ParticleSystem>();
        _droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _droplets.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.44f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.095f);
        main.startColor = _dropletColor;
        main.gravityModifier = 0.55f;
        main.maxParticles = 24;

        var emission = _droplets.emission;
        emission.enabled = false;

        var shape = _droplets.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.14f;
        shape.arc = 180f;
        shape.rotation = new Vector3(0f, 0f, 0f);

        var col = _droplets.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = gradient;

        var sizeOverLife = _droplets.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        var psRenderer = _droplets.GetComponent<ParticleSystemRenderer>();
        _dropletMaterial = new Material(_parentRenderer.sharedMaterial)
        {
            mainTexture = ResolveDotTexture(),
            hideFlags = HideFlags.HideAndDontSave
        };
        psRenderer.sharedMaterial = _dropletMaterial;
        psRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
        psRenderer.sortingOrder = _parentRenderer.sortingOrder + 1;
    }

    /// <summary>플레이어의 현재 스프라이트·방향·부유 고도에 맞춰 반사 위치와 셰이더 값을 갱신합니다.</summary>
    private void SyncReflection()
    {
        if (!_reflectionRenderer || !_parentRenderer) return;
        bool visible = _active && _stepAlpha > 0.01f && (_onPuddle || _southIsPuddle) &&
            _parentRenderer.enabled && _parentRenderer.sprite && _parentRenderer.color.a > 0.01f;
        _reflectionRenderer.enabled = visible;
        if (!visible) return;

        bool useShoreLayout = _southIsPuddle;
        float targetScaleY = useShoreLayout ? _shoreScaleY : _onPuddleScaleY;
        float targetAnchorY = useShoreLayout ? _shoreAnchorY : _onPuddleAnchorY;
        if (!_layoutInitialized || _paused)
        {
            _currentScaleY = targetScaleY;
            _currentAnchorY = targetAnchorY;
            _layoutInitialized = true;
        }
        else
        {
            float blend = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.005f, _layoutSmoothTime));
            _currentScaleY = Mathf.Lerp(_currentScaleY, targetScaleY, blend);
            _currentAnchorY = Mathf.Lerp(_currentAnchorY, targetAnchorY, blend);
        }

        Vector3 ground = _feedback ? _feedback.GroundPosition : transform.position;
        float lift = _feedback ? _feedback.CurrentLift : 0f;

        // 반사 발끝이 플레이어 발 아래 수면에 놓이도록 중심 Y를 계산하고 회전 축소 배율을 반영합니다.
        float reflectionFeetY = ground.y - (_currentAnchorY + lift * _liftMirrorFactor) * _stepScale;
        float reflectionCenterY = reflectionFeetY - _footOffset * _currentScaleY * _stepScale;
        _reflectionTransform.position = new Vector3(ground.x, reflectionCenterY, ground.z);
        _reflectionTransform.rotation = Quaternion.identity;

        Vector3 parentScale = transform.localScale;
        float invScaleX = Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f;
        float invScaleY = Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f;
        _reflectionTransform.localScale = new Vector3(invScaleX * _stepScale, _currentScaleY * invScaleY * _stepScale, 1f);

        _reflectionRenderer.sprite = _parentRenderer.sprite;
        _reflectionRenderer.flipX = _parentRenderer.flipX;
        _reflectionRenderer.flipY = true;
        _reflectionRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
        _reflectionRenderer.sortingOrder = _reflectionSortingOrder;

        float alpha = _reflectionColor.a * _parentRenderer.color.a * _stepAlpha;
        _reflectionRenderer.color = new Color(_reflectionColor.r, _reflectionColor.g, _reflectionColor.b, alpha);

        if (_runtimeMaterial)
        {
            _runtimeMaterial.SetColor(ColorId, Color.white);
            _runtimeMaterial.SetFloat(WaveAmplitudeId, _waveAmplitude);
            _runtimeMaterial.SetFloat(WaveFrequencyId, _waveFrequency);
            _runtimeMaterial.SetFloat(WaveSpeedId, _waveSpeed);
            _runtimeMaterial.SetFloat(FadeStartId, _fadeStart);
            _runtimeMaterial.SetFloat(FadeEndId, _fadeEnd);
            _runtimeMaterial.SetFloat(BottomAlphaId, _bottomAlpha);
            _runtimeMaterial.SetFloat(WaterTimeId, _waterTime);
        }
    }

    /// <summary>물웅덩이 진입 순간 발밑 수면 파문과 작은 물방울을 방출합니다.</summary>
    private void TriggerPuddleEntry()
    {
        Vector3 ground = _feedback ? _feedback.GroundPosition : transform.position;
        SpawnRipple(new Vector3(ground.x, ground.y + _rippleOffsetY, ground.z),
            _entryRippleDuration, _entryRippleStartSize, _entryRippleEndSize, _rippleColor.a);

        if (_droplets && _entryDropletCount > 0)
        {
            _dropletTransform.position = new Vector3(ground.x, ground.y + _dropletOffsetY, ground.z);
            var main = _droplets.main;
            main.startColor = _dropletColor;
            _droplets.Emit(_entryDropletCount);
        }
    }

    /// <summary>물웅덩이 위에 머무는 동안 잔잔한 수면 파문을 주기적으로 생성합니다.</summary>
    /// <param name="deltaTime">경과 시간(초)입니다.</param>
    private void TickAmbientRipple(float deltaTime)
    {
        if (!_active || !_onPuddle || _stepScale < 0.99f || !_parentRenderer.enabled) return;
        _ambientTimer -= deltaTime;
        if (_ambientTimer > 0f) return;

        _ambientTimer = _ambientRippleInterval;
        Vector3 ground = _feedback ? _feedback.GroundPosition : transform.position;
        SpawnRipple(new Vector3(ground.x, ground.y + _rippleOffsetY, ground.z),
            _ambientRippleDuration, _entryRippleStartSize, _ambientRippleEndSize,
            _rippleColor.a * _ambientRippleAlpha);
    }

    /// <summary>파문 풀에서 다음 슬롯을 꺼내 지정한 월드 좌표에 수면 파문을 시작합니다.</summary>
    private void SpawnRipple(Vector3 worldPos, float duration, float startSize, float endSize, float peakAlpha)
    {
        if (_ripples == null || _ripples.Length == 0) return;
        ref var slot = ref _ripples[_nextRipple];
        _nextRipple = (_nextRipple + 1) % _ripples.Length;
        slot.WorldPos = worldPos;
        slot.Elapsed = 0f;
        slot.Duration = Mathf.Max(0.05f, duration);
        slot.StartSize = startSize;
        slot.EndSize = endSize;
        slot.PeakAlpha = peakAlpha;
        slot.Active = true;
        slot.Renderer.enabled = true;
        UpdateRippleVisual(ref slot);
    }

    /// <summary>활성 파문 링의 크기와 투명도를 진행시키고 완료된 슬롯을 비활성화합니다.</summary>
    /// <param name="deltaTime">경과 시간(초)입니다.</param>
    private void TickRipples(float deltaTime)
    {
        if (_ripples == null) return;
        for (int i = 0; i < _ripples.Length; i++)
        {
            if (!_ripples[i].Active) continue;
            _ripples[i].Elapsed += deltaTime;
            if (_ripples[i].Elapsed >= _ripples[i].Duration)
            {
                _ripples[i].Active = false;
                _ripples[i].Renderer.enabled = false;
                continue;
            }
            UpdateRippleVisual(ref _ripples[i]);
        }
    }

    /// <summary>파문 하나를 생성 당시의 월드 좌표에 고정하고 크기·투명도를 반영합니다.</summary>
    private void UpdateRippleVisual(ref RippleInstance slot)
    {
        float t = Mathf.Clamp01(slot.Elapsed / slot.Duration);
        float easeOut = 1f - (1f - t) * (1f - t);
        float size = Mathf.Lerp(slot.StartSize, slot.EndSize, easeOut);
        float fadeIn = Mathf.Clamp01(t / 0.12f);
        float fadeOut = 1f - easeOut;
        float alpha = slot.PeakAlpha * fadeIn * fadeOut;

        slot.Transform.position = slot.WorldPos;
        slot.Transform.rotation = Quaternion.identity;
        Vector3 parentScale = transform.localScale;
        float invX = Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f;
        float invY = Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f;
        slot.Transform.localScale = new Vector3(size * invX, size * _rippleAspectY * invY, 1f);
        slot.Renderer.color = new Color(_rippleColor.r, _rippleColor.g, _rippleColor.b, alpha);
    }

    /// <summary>진행 중인 모든 파문을 즉시 숨깁니다.</summary>
    private void ClearRipples()
    {
        if (_ripples == null) return;
        for (int i = 0; i < _ripples.Length; i++)
        {
            _ripples[i].Active = false;
            if (_ripples[i].Renderer) _ripples[i].Renderer.enabled = false;
        }
    }

    /// <summary>부드러운 수면 파문 원형 링 스프라이트를 1회 생성해 공유합니다.</summary>
    /// <returns>1×1 월드 유닛 크기의 프로시저럴 파문 링 스프라이트입니다.</returns>
    private static Sprite ResolveRingSprite()
    {
        if (_sharedRingSprite) return _sharedRingSprite;

        _sharedRingTexture = new Texture2D(EffectTextureSize, EffectTextureSize, TextureFormat.RGBA32, false)
        {
            name = "WaterRippleRingTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float center = (EffectTextureSize - 1) * 0.5f;
        float radius = center - 1f;
        var pixels = new Color32[EffectTextureSize * EffectTextureSize];
        for (int y = 0; y < EffectTextureSize; y++)
        for (int x = 0; x < EffectTextureSize; x++)
        {
            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
            float ringDist = Mathf.Abs(dist - 0.80f);
            float u = Mathf.InverseLerp(0.16f, 0f, ringDist);
            float alpha = u * u * (3f - 2f * u);
            byte a = (byte)Mathf.RoundToInt(alpha * 255f);
            pixels[y * EffectTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedRingTexture.SetPixels32(pixels);
        _sharedRingTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _sharedRingSprite = Sprite.Create(_sharedRingTexture,
            new Rect(0f, 0f, EffectTextureSize, EffectTextureSize),
            new Vector2(0.5f, 0.5f), EffectTextureSize);
        _sharedRingSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedRingSprite;
    }

    /// <summary>부드러운 원형 물방울 파티클 텍스처를 1회 생성해 공유합니다.</summary>
    /// <returns>물방울 ParticleSystem 머티리얼에 연결할 소프트 원형 텍스처입니다.</returns>
    private static Texture2D ResolveDotTexture()
    {
        if (_sharedDotTexture) return _sharedDotTexture;

        _sharedDotTexture = new Texture2D(EffectTextureSize, EffectTextureSize, TextureFormat.RGBA32, false)
        {
            name = "WaterDropletDotTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float center = (EffectTextureSize - 1) * 0.5f;
        float radius = center - 1f;
        var pixels = new Color32[EffectTextureSize * EffectTextureSize];
        for (int y = 0; y < EffectTextureSize; y++)
        for (int x = 0; x < EffectTextureSize; x++)
        {
            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
            float u = Mathf.InverseLerp(1f, 0.15f, dist);
            float alpha = u * u * (3f - 2f * u);
            byte a = (byte)Mathf.RoundToInt(alpha * 255f);
            pixels[y * EffectTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedDotTexture.SetPixels32(pixels);
        _sharedDotTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return _sharedDotTexture;
    }

    #endregion
}
