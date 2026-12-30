using UnityEngine;

/// <summary>플레이어가 함정 위에 있을 때 부유 높이, 바닥 그림자 연동, 마법 부유 링 및 함정별 파티클을 제어합니다.</summary>
[DisallowMultipleComponent]
public sealed class PlayerTrapFeedback : MonoBehaviour
{
    #region Constants and Fields

    // 코드로 1회 생성해 공유하는 마법 링, 열기 글로우, 스파클 입자 텍스처 해상도입니다.
    private const int AuraTextureSize = 128;
    private const int GlowTextureSize = 64;

    private static Texture2D _sharedAuraTexture;
    private static Sprite _sharedAuraSprite;
    private static Texture2D _sharedGlowTexture;
    private static Sprite _sharedGlowSprite;
    private static Texture2D _sharedSparkTexture;

    [Header("함정별 부유 높이")]
    [Tooltip("구멍(Hole) 위에서 플레이어가 떠 있는 기본 높이입니다. 단위는 월드 유닛입니다.")]
    [SerializeField, Min(0f)] private float _holeHoverHeight = 0.15f;
    [Tooltip("불구덩이(FirePit) 위에서 플레이어가 떠 있는 기본 높이입니다. 단위는 월드 유닛입니다.")]
    [SerializeField, Min(0f)] private float _firePitHoverHeight = 0.14f;
    [Tooltip("물웅덩이(Puddle) 위에서 플레이어가 떠 있는 기본 높이입니다. 단위는 월드 유닛입니다.")]
    [SerializeField, Min(0f)] private float _puddleHoverHeight = 0.14f;
    [Tooltip("바위가시(Spikes) 위에서 플레이어가 떠 있는 기본 높이입니다. 가시에 닿지 않도록 약간 더 높게 띄웁니다.")]
    [SerializeField, Min(0f)] private float _spikesHoverHeight = 0.19f;

    [Header("둥실거림 연출")]
    [Tooltip("부유 중 위아래로 흔들리는 진폭입니다. 0이면 고정 높이로 떠 있습니다.")]
    [SerializeField, Min(0f)] private float _bobAmplitude = 0.032f;
    [Tooltip("초당 둥실거림 왕복 횟수(Hz)입니다.")]
    [SerializeField, Min(0f)] private float _bobFrequency = 0.85f;
    [Tooltip("함정 진입·이탈 시 부유 높이가 목표값에 수렴하는 감쇠 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float _liftSmoothTime = 0.08f;

    [Header("그림자 연동")]
    [Tooltip("켜면 바닥이 없는 구멍(Hole) 위에서 플레이어 그림자를 숨깁니다.")]
    [SerializeField] private bool _hideShadowOnHole = true;
    [Tooltip("물웅덩이(Puddle) 위에서 그림자 불투명도에 곱할 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _puddleShadowAlphaScale = 0.22f;

    [Header("마법 부유 링 (함정 4종)")]
    [Tooltip("발밑 마법 부유 링의 지름(월드 유닛)입니다.")]
    [SerializeField, Min(0.1f)] private float _auraSize = 0.72f;
    [Tooltip("탑다운 원근감을 위한 마법 링 타원의 세로 비율입니다.")]
    [SerializeField, Range(0.25f, 1f)] private float _auraAspectY = 0.44f;
    [Tooltip("논리 바닥 중심 기준 마법 링의 세로 오프셋입니다.")]
    [SerializeField] private float _auraOffsetY = -0.35f;
    [Tooltip("마법 링이 바닥 면 위에서 회전하는 속도(초당 도)입니다.")]
    [SerializeField] private float _auraSpinSpeed = 52f;
    [Tooltip("구멍(Hole) 위 마법 부유 링의 색상과 불투명도입니다.")]
    [SerializeField] private Color _holeAuraColor = new(0.72f, 0.44f, 1.0f, 0.88f);
    [Tooltip("불구덩이(FirePit) 위 보호 마법 링의 색상과 불투명도입니다.")]
    [SerializeField] private Color _firePitAuraColor = new(1.0f, 0.74f, 0.30f, 0.84f);
    [Tooltip("물웅덩이(Puddle) 위 수면 부유 마법 링의 색상과 불투명도입니다.")]
    [SerializeField] private Color _puddleAuraColor = new(0.58f, 0.96f, 1.0f, 0.90f);
    [Tooltip("바위가시(Spikes) 위 보호 마법 링의 색상과 불투명도입니다.")]
    [SerializeField] private Color _spikesAuraColor = new(0.98f, 0.99f, 1.0f, 0.92f);
    [Tooltip("불구덩이(FirePit) 위 플레이어 하단에 은은하게 비치는 열기 반사 글로우 색상입니다.")]
    [SerializeField] private Color _fireUnderGlowColor = new(1.0f, 0.56f, 0.16f, 0.36f);

    [Header("함정별 파티클 (함정 4종)")]
    [Tooltip("구멍(Hole) 위에서 초당 방출되는 마력 입자 수입니다.")]
    [SerializeField, Min(0f)] private float _holeEmitRate = 7.5f;
    [Tooltip("불구덩이(FirePit) 위에서 초당 방출되는 열기 불티 입자 수입니다.")]
    [SerializeField, Min(0f)] private float _firePitEmitRate = 11.5f;
    [Tooltip("물웅덩이(Puddle) 위에서 초당 방출되는 수면 마력 입자 수입니다.")]
    [SerializeField, Min(0f)] private float _puddleEmitRate = 6.5f;
    [Tooltip("바위가시(Spikes) 위에서 초당 방출되는 마법 반짝임 입자 수입니다.")]
    [SerializeField, Min(0f)] private float _spikesEmitRate = 8.5f;
    [Tooltip("구멍(Hole) 마력 입자 시작 색상입니다.")]
    [SerializeField] private Color _holeParticleColorA = new(0.74f, 0.46f, 1.0f, 0.92f);
    [Tooltip("구멍(Hole) 마력 입자 보조 색상입니다.")]
    [SerializeField] private Color _holeParticleColorB = new(0.86f, 0.72f, 1.0f, 0.92f);
    [Tooltip("불구덩이(FirePit) 불티 입자 주황 색상입니다.")]
    [SerializeField] private Color _fireParticleColorA = new(1.0f, 0.48f, 0.12f, 0.95f);
    [Tooltip("불구덩이(FirePit) 불티 입자 밝은 노랑 색상입니다.")]
    [SerializeField] private Color _fireParticleColorB = new(1.0f, 0.88f, 0.32f, 0.95f);
    [Tooltip("물웅덩이(Puddle) 수면 입자 하늘 색상입니다.")]
    [SerializeField] private Color _puddleParticleColorA = new(0.46f, 0.90f, 1.0f, 0.90f);
    [Tooltip("물웅덩이(Puddle) 수면 입자 밝은 백청 색상입니다.")]
    [SerializeField] private Color _puddleParticleColorB = new(0.90f, 0.99f, 1.0f, 0.92f);
    [Tooltip("바위가시(Spikes) 반짝임 입자 기본 흰색입니다.")]
    [SerializeField] private Color _spikesParticleColorA = new(0.94f, 0.97f, 1.0f, 0.95f);
    [Tooltip("바위가시(Spikes) 반짝임 입자 밝은 순백색입니다.")]
    [SerializeField] private Color _spikesParticleColorB = new(1.0f, 1.0f, 1.0f, 0.98f);

    // 플레이어 본체 렌더러와 그림자 컴포넌트입니다.
    private SpriteRenderer _parentRenderer;
    private ObjectShadow _shadow;
    // 발밑 원근 타원 마법 링과 불구덩이 하단 열기 글로우 렌더러입니다.
    private Transform _auraHolder;
    private Transform _auraRingTransform;
    private SpriteRenderer _auraRenderer;
    private Transform _fireGlowTransform;
    private SpriteRenderer _fireGlowRenderer;
    // 3종 함정이 공유하는 월드 공간 파티클 시스템과 머티리얼입니다.
    private ParticleSystem _particles;
    private Material _particleMaterial;

    // 부유 오프셋을 제외한 플레이어의 논리 바닥 월드 좌표입니다.
    private Vector3 _groundPosition;
    // 논리 좌표가 한 번 이상 등록된 뒤에만 위치를 갱신합니다.
    private bool _hasGround;
    // 배치 또는 NPC 실행 중 화면에 표시될 때만 연출을 활성화합니다.
    private bool _active;
    // 일시정지나 팝업 동결 중에는 둥실거림, 링 회전, 파티클을 멈춥니다.
    private bool _paused;
    // 한 칸 이동 중에는 AnimateStep이 위치를 직접 구동합니다.
    private bool _inStep;
    // 현재 플레이어가 밟고 있는 타일의 점유물입니다.
    private InteractionPiece _currentTrap;
    // 감쇠를 거쳐 수렴할 기본 부유 높이(둥실거림 제외)입니다.
    private float _targetLift;
    // 현재 보간된 기본 부유 높이(둥실거림 제외)입니다.
    private float _baseLift;
    // 실제 Transform과 그림자에 적용된 최종 부유 높이입니다.
    private float _appliedLift;
    // 큐브 면 회전 축소 구간에 맞춰 월드 부유 높이에 곱할 스케일입니다.
    private float _liftScale = 1f;
    // 둥실거림 사인파에 사용할 누적 시간(초)입니다.
    private float _bobTime;
    // 마법 링의 회전 각도, 페이드, 색상 보간 및 파티클 방출 누적치입니다.
    private float _auraAngle;
    private float _auraAlpha;
    private Color _auraCurrentColor;
    private float _fireGlowAlpha;
    private float _emitAccumulator;

    // 한 칸 이동 보간에 사용할 출발 높이 및 출발·도착 칸 함정 정보입니다.
    private float _stepStartLift;
    private InteractionPiece _stepFromTrap;
    private InteractionPiece _stepToTrap;

    #endregion

    #region Public Properties

    /// <summary>현재 반영 중인 함정 점유물입니다. 함정이 아니거나 비활성이면 Empty입니다.</summary>
    internal InteractionPiece CurrentTrap => _active ? _currentTrap : InteractionPiece.Empty;

    /// <summary>현재 플레이어에 적용된 최종 부유 높이(월드 유닛)입니다.</summary>
    internal float CurrentLift => _appliedLift;

    /// <summary>부유 오프셋을 제외한 플레이어의 현재 논리 바닥 월드 좌표입니다.</summary>
    internal Vector3 GroundPosition => _groundPosition;

    /// <summary>함정 부유 연출이 활성화되어 있으면 true입니다.</summary>
    internal bool IsFeedbackActive => _active;

    /// <summary>일시정지 또는 팝업 동결로 연출 시간이 멈춰 있으면 true입니다.</summary>
    internal bool IsPaused => _paused;

    /// <summary>현재 발밑 마법 부유 링이 화면에 표시 중이면 true입니다.</summary>
    internal bool IsAuraVisible => _auraRenderer && _auraRenderer.enabled;

    /// <summary>현재 불구덩이 하단 열기 글로우가 표시 중이면 true입니다.</summary>
    internal bool IsFireGlowVisible => _fireGlowRenderer && _fireGlowRenderer.enabled;

    /// <summary>현재 살아 있는 함정 파티클 입자 수입니다.</summary>
    internal int ActiveParticleCount => _particles ? _particles.particleCount : 0;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>본체 렌더러와 그림자를 캐싱하고 마법 링·글로우·파티클 자식을 생성합니다.</summary>
    private void Awake()
    {
        _parentRenderer = GetComponent<SpriteRenderer>();
        _shadow = GetComponent<ObjectShadow>();
        _auraCurrentColor = _holeAuraColor;
        EnsureAuraAndGlow();
        EnsureParticles();
    }

    /// <summary>비활성화되면 마법 링, 열기 글로우와 파티클을 즉시 정리합니다.</summary>
    private void OnDisable()
    {
        HideAuraAndGlow();
        if (_particles) _particles.Clear(true);
    }

    /// <summary>정지 상태에서 부유 높이, 둥실거림, 마법 링과 함정별 파티클을 갱신합니다.</summary>
    private void Update()
    {
        if (!_hasGround || _paused) return;
        float dt = Time.deltaTime;
        if (_active)
        {
            _bobTime += dt;
            _auraAngle = (_auraAngle + _auraSpinSpeed * dt) % 360f;
        }

        if (!_inStep)
        {
            if (!_active)
            {
                if (_appliedLift > 0f || _baseLift > 0f)
                {
                    _baseLift = 0f;
                    ApplyVisualState();
                }
            }
            else
            {
                float blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.005f, _liftSmoothTime));
                _baseLift = Mathf.Lerp(_baseLift, _targetLift, blend);
                if (Mathf.Abs(_baseLift - _targetLift) < 0.0002f) _baseLift = _targetLift;
                ApplyVisualState();
            }
        }

        UpdateAuraAndGlow(dt);
        EmitTrapParticles(dt);
    }

    /// <summary>런타임에 생성한 자식 오브젝트와 파티클 머티리얼을 정리합니다.</summary>
    private void OnDestroy()
    {
        if (_particleMaterial) Destroy(_particleMaterial);
        if (_auraHolder) Destroy(_auraHolder.gameObject);
        if (_fireGlowTransform) Destroy(_fireGlowTransform.gameObject);
        if (_particles) Destroy(_particles.gameObject);
    }

    #endregion

    #region Internal Methods

    /// <summary>지정한 타일 점유물에 대응하는 기본 부유 높이를 반환합니다.</summary>
    /// <param name="piece">판정할 타일의 점유물입니다.</param>
    /// <returns>함정이면 설정된 부유 높이, 그 외에는 0입니다.</returns>
    internal float GetBaseHoverHeight(InteractionPiece piece) => piece switch
    {
        InteractionPiece.Hole => _holeHoverHeight,
        InteractionPiece.Pit => _firePitHoverHeight,
        InteractionPiece.Puddle => _puddleHoverHeight,
        InteractionPiece.Spikes => _spikesHoverHeight,
        _ => 0f
    };

    /// <summary>현재 칸의 논리 바닥 좌표와 함정 상태를 부드러운 전환으로 갱신합니다.</summary>
    /// <param name="groundPosition">부유 오프셋이 없는 플레이어의 논리 바닥 월드 좌표입니다.</param>
    /// <param name="trap">플레이어가 서 있는 타일의 점유물입니다.</param>
    /// <param name="active">화면에서 플레이어가 표시되어 부유 연출을 켤지 여부입니다.</param>
    internal void SetStandingState(Vector3 groundPosition, InteractionPiece trap, bool active)
    {
        _groundPosition = groundPosition;
        _hasGround = true;
        _inStep = false;
        _active = active;
        _liftScale = 1f;
        _currentTrap = trap;
        _targetLift = active ? GetBaseHoverHeight(trap) : 0f;
        if (!active)
        {
            _baseLift = 0f;
            _bobTime = 0f;
        }
        else if (_targetLift <= 0.0001f && _baseLift <= 0.0001f)
        {
            _bobTime = 0f;
        }
        ApplyVisualState();
        SyncAuraTransforms();
    }

    /// <summary>보드 로드, 되돌리기, 화면 복귀 시 보간 없이 목표 부유 및 오라 상태로 즉시 맞춥니다.</summary>
    /// <param name="groundPosition">부유 오프셋이 없는 플레이어의 논리 바닥 월드 좌표입니다.</param>
    /// <param name="trap">플레이어가 서 있는 타일의 점유물입니다.</param>
    /// <param name="active">화면에서 플레이어가 표시되어 부유 연출을 켤지 여부입니다.</param>
    internal void SnapStandingState(Vector3 groundPosition, InteractionPiece trap, bool active)
    {
        _groundPosition = groundPosition;
        _hasGround = true;
        _inStep = false;
        _active = active;
        _liftScale = 1f;
        _currentTrap = trap;
        _targetLift = active ? GetBaseHoverHeight(trap) : 0f;
        _baseLift = _targetLift;
        if (!active || _targetLift <= 0.0001f) _bobTime = 0f;

        bool hasAura = active && HasMagicAura(trap);
        _auraAlpha = hasAura ? 1f : 0f;
        if (hasAura) _auraCurrentColor = GetAuraColor(trap);
        _fireGlowAlpha = active && trap == InteractionPiece.Pit ? 1f : 0f;
        _emitAccumulator = 0f;

        ApplyVisualState();
        SyncAuraTransforms();
    }

    /// <summary>부유 위상과 보간을 유지한 채 플레이어의 논리 바닥 좌표만 최신으로 갱신합니다.</summary>
    /// <param name="groundPosition">부유 오프셋이 없는 플레이어의 논리 바닥 월드 좌표입니다.</param>
    internal void UpdateGroundPosition(Vector3 groundPosition)
    {
        _groundPosition = groundPosition;
        _hasGround = true;
        _liftScale = 1f;
        ApplyVisualState();
        SyncAuraTransforms();
    }

    /// <summary>한 칸 이동이 시작될 때 출발 높이와 도착 칸 함정을 기록합니다.</summary>
    /// <param name="startGround">출발 칸의 논리 바닥 월드 좌표입니다.</param>
    /// <param name="fromTrap">출발 칸의 점유물입니다.</param>
    /// <param name="toTrap">이동 완료 후 도착 칸에 남을 점유물입니다.</param>
    internal void BeginStep(Vector3 startGround, InteractionPiece fromTrap, InteractionPiece toTrap)
    {
        _groundPosition = startGround;
        _hasGround = true;
        _inStep = true;
        _active = true;
        _liftScale = 1f;
        _stepStartLift = _baseLift;
        _stepFromTrap = fromTrap;
        _stepToTrap = toTrap;
        _currentTrap = fromTrap;
        _targetLift = GetBaseHoverHeight(toTrap);
    }

    /// <summary>같은 면 및 면 경계 이동 전체 구간에서 출발 높이와 도착 높이를 연속 보간합니다.</summary>
    /// <param name="groundPosition">현재 프레임의 논리 바닥(또는 회전 표면) 월드 좌표입니다.</param>
    /// <param name="progress">0에서 1 사이의 전체 한 칸 이동 진행률입니다.</param>
    /// <param name="liftScale">면 회전 축소에 맞춰 부유 오프셋에 곱할 배율입니다. 일반 이동에서는 1입니다.</param>
    internal void SampleStep(Vector3 groundPosition, float progress, float liftScale = 1f)
    {
        _groundPosition = groundPosition;
        _hasGround = true;
        _liftScale = Mathf.Max(0.01f, liftScale);
        float t = Mathf.Clamp01(progress);
        float smooth = t * t * (3f - 2f * t);
        _baseLift = Mathf.Lerp(_stepStartLift, GetBaseHoverHeight(_stepToTrap), smooth);
        _currentTrap = t < 0.5f ? _stepFromTrap : _stepToTrap;
        ApplyVisualState();
        SyncAuraTransforms();
    }

    /// <summary>넉백, 관찰 전환, 동기식 검증 등에서 부유 오프셋과 오라·파티클을 즉시 해제합니다.</summary>
    /// <param name="groundPosition">플레이어를 배치할 논리 바닥 월드 좌표입니다.</param>
    internal void SuppressImmediate(Vector3 groundPosition)
    {
        _groundPosition = groundPosition;
        _hasGround = true;
        _inStep = false;
        _active = false;
        _liftScale = 1f;
        _currentTrap = InteractionPiece.Empty;
        _targetLift = 0f;
        _baseLift = 0f;
        _appliedLift = 0f;
        _bobTime = 0f;
        _auraAlpha = 0f;
        _fireGlowAlpha = 0f;
        _emitAccumulator = 0f;
        transform.position = groundPosition;
        SyncShadow(0f, forceHidden: false, alphaScale: 1f);
        HideAuraAndGlow();
        if (_particles) _particles.Clear(true);
    }

    /// <summary>일시정지 또는 팝업 동결 시 둥실거림, 링 회전 및 함정 파티클을 멈추거나 재개합니다.</summary>
    /// <param name="paused">정지하려면 true, 재개하려면 false입니다.</param>
    internal void SetPaused(bool paused)
    {
        if (_paused == paused) return;
        _paused = paused;
        if (!_particles) return;
        if (paused) _particles.Pause(true);
        else _particles.Play(true);
    }

    #endregion

    #region Private Methods

    /// <summary>도메인 재로드 비활성 환경에서도 공유 프로시저럴 텍스처 참조를 초기화합니다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAssets()
    {
        _sharedAuraSprite = null;
        _sharedAuraTexture = null;
        _sharedGlowSprite = null;
        _sharedGlowTexture = null;
        _sharedSparkTexture = null;
    }

    /// <summary>마법 부유 링을 표시할 함정 4종인지 판정합니다.</summary>
    /// <param name="piece">검사할 타일 점유물입니다.</param>
    /// <returns>구멍, 불구덩이, 물웅덩이, 바위가시 중 하나이면 true입니다.</returns>
    private static bool HasMagicAura(InteractionPiece piece) =>
        piece is InteractionPiece.Hole or InteractionPiece.Pit or InteractionPiece.Puddle or InteractionPiece.Spikes;

    /// <summary>함정 종류에 대응하는 마법 부유 링 색상을 반환합니다.</summary>
    /// <param name="piece">현재 함정 점유물입니다.</param>
    /// <returns>함정별 마법 링 기본 색상입니다.</returns>
    private Color GetAuraColor(InteractionPiece piece) => piece switch
    {
        InteractionPiece.Hole => _holeAuraColor,
        InteractionPiece.Pit => _firePitAuraColor,
        InteractionPiece.Puddle => _puddleAuraColor,
        InteractionPiece.Spikes => _spikesAuraColor,
        _ => _holeAuraColor
    };

    /// <summary>논리 바닥 좌표에 현재 부유 높이와 둥실거림을 더해 Transform과 그림자를 갱신합니다.</summary>
    private void ApplyVisualState()
    {
        if (!_hasGround) return;
        float referenceHeight = Mathf.Max(GetBaseHoverHeight(_currentTrap), 0.14f);
        float bobWeight = _active ? Mathf.Clamp01(_baseLift / referenceHeight) : 0f;
        float bob = bobWeight > 0.0001f
            ? Mathf.Sin(_bobTime * _bobFrequency * Mathf.PI * 2f) * _bobAmplitude * bobWeight
            : 0f;
        _appliedLift = _active && _baseLift > 0.0001f ? Mathf.Max(0f, _baseLift + bob) : 0f;

        transform.position = _groundPosition + Vector3.up * (_appliedLift * _liftScale);

        bool hideShadow = _active && _hideShadowOnHole && _currentTrap == InteractionPiece.Hole;
        float alphaScale = _active && _currentTrap == InteractionPiece.Puddle ? _puddleShadowAlphaScale : 1f;
        SyncShadow(_appliedLift, hideShadow, alphaScale);
    }

    /// <summary>플레이어에 부착된 ObjectShadow에 현재 부유 고도와 숨김 상태를 전달합니다.</summary>
    /// <param name="elevation">바닥에서 떠 있는 높이입니다.</param>
    /// <param name="forceHidden">구멍 위처럼 바닥이 없어 그림자를 숨길지 여부입니다.</param>
    /// <param name="alphaScale">물웅덩이 등 특수 지형에서 그림자 투명도에 곱할 비율입니다.</param>
    private void SyncShadow(float elevation, bool forceHidden, float alphaScale)
    {
        if (!_shadow) _shadow = GetComponent<ObjectShadow>();
        if (_shadow) _shadow.SetElevation(elevation, forceHidden, alphaScale);
    }

    /// <summary>원근 회전 마법 링과 불구덩이 하단 열기 글로우 자식을 한 번만 생성합니다.</summary>
    private void EnsureAuraAndGlow()
    {
        if (!_parentRenderer) _parentRenderer = GetComponent<SpriteRenderer>();
        if (!_parentRenderer) return;

        if (!_auraHolder)
        {
            var holder = new GameObject("TrapAuraHolder");
            holder.layer = gameObject.layer;
            _auraHolder = holder.transform;
            _auraHolder.SetParent(transform, false);

            var ring = new GameObject("TrapAuraRing");
            ring.layer = gameObject.layer;
            _auraRingTransform = ring.transform;
            _auraRingTransform.SetParent(_auraHolder, false);
            _auraRingTransform.localPosition = Vector3.zero;
            _auraRingTransform.localScale = Vector3.one;

            _auraRenderer = ring.AddComponent<SpriteRenderer>();
            _auraRenderer.sprite = ResolveAuraSprite();
            _auraRenderer.sharedMaterial = _parentRenderer.sharedMaterial;
            _auraRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
            _auraRenderer.sortingOrder = _parentRenderer.sortingOrder - 1;
            _auraRenderer.enabled = false;
        }

        if (!_fireGlowTransform)
        {
            var glow = new GameObject("FireUnderGlow");
            glow.layer = gameObject.layer;
            _fireGlowTransform = glow.transform;
            _fireGlowTransform.SetParent(transform, false);

            _fireGlowRenderer = glow.AddComponent<SpriteRenderer>();
            _fireGlowRenderer.sprite = ResolveGlowSprite();
            _fireGlowRenderer.sharedMaterial = _parentRenderer.sharedMaterial;
            _fireGlowRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
            _fireGlowRenderer.sortingOrder = _parentRenderer.sortingOrder - 1;
            _fireGlowRenderer.enabled = false;
        }
    }

    /// <summary>3종 함정이 공유하는 월드 공간 마법·불티·반짝임 ParticleSystem을 코드로 구성합니다.</summary>
    private void EnsureParticles()
    {
        if (_particles) return;
        if (!_parentRenderer) _parentRenderer = GetComponent<SpriteRenderer>();
        if (!_parentRenderer) return;

        var obj = new GameObject("TrapParticles");
        obj.layer = gameObject.layer;
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = Vector3.zero;

        _particles = obj.AddComponent<ParticleSystem>();
        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.7f;
        main.startSpeed = 0f;
        main.startSize = 0.08f;
        main.maxParticles = 48;

        var emission = _particles.emission;
        emission.enabled = false;

        var col = _particles.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0.85f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = gradient;

        var sizeOverLife = _particles.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 0.25f)));

        var psRenderer = _particles.GetComponent<ParticleSystemRenderer>();
        _particleMaterial = new Material(_parentRenderer.sharedMaterial)
        {
            mainTexture = ResolveSparkTexture(),
            hideFlags = HideFlags.HideAndDontSave
        };
        psRenderer.sharedMaterial = _particleMaterial;
        psRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
        psRenderer.sortingOrder = _parentRenderer.sortingOrder + 1;
    }

    /// <summary>마법 부유 링과 불구덩이 하단 글로우의 페이드와 색상을 감쇠 갱신합니다.</summary>
    /// <param name="deltaTime">경과 시간(초)입니다.</param>
    private void UpdateAuraAndGlow(float deltaTime)
    {
        float blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _liftSmoothTime));
        bool wantAura = _active && HasMagicAura(_currentTrap);
        _auraAlpha = Mathf.Lerp(_auraAlpha, wantAura ? 1f : 0f, blend);
        if (Mathf.Abs(_auraAlpha - (wantAura ? 1f : 0f)) < 0.005f) _auraAlpha = wantAura ? 1f : 0f;

        if (wantAura)
            _auraCurrentColor = Color.Lerp(_auraCurrentColor, GetAuraColor(_currentTrap), blend);

        bool wantFireGlow = _active && _currentTrap == InteractionPiece.Pit;
        _fireGlowAlpha = Mathf.Lerp(_fireGlowAlpha, wantFireGlow ? 1f : 0f, blend);
        if (Mathf.Abs(_fireGlowAlpha - (wantFireGlow ? 1f : 0f)) < 0.005f) _fireGlowAlpha = wantFireGlow ? 1f : 0f;

        SyncAuraTransforms();
    }

    /// <summary>마법 링과 불구덩이 하단 글로우의 월드 좌표, 원근 타원 스케일과 투명도를 동기화합니다.</summary>
    private void SyncAuraTransforms()
    {
        if (!_parentRenderer || !_hasGround) return;
        bool parentVisible = _parentRenderer.enabled && _parentRenderer.color.a > 0.01f;

        Vector3 parentScale = transform.localScale;
        float invX = Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f;
        float invY = Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f;

        if (_auraRenderer && _auraHolder && _auraRingTransform)
        {
            float alpha = _auraCurrentColor.a * _auraAlpha * _parentRenderer.color.a;
            bool visible = parentVisible && alpha > 0.01f;
            _auraRenderer.enabled = visible;
            if (visible)
            {
                float pulse = 1f + Mathf.Sin(_bobTime * _bobFrequency * Mathf.PI * 2f) * 0.045f;
                float size = _auraSize * pulse * _liftScale;
                _auraHolder.position = new Vector3(_groundPosition.x, _groundPosition.y + _auraOffsetY * _liftScale, _groundPosition.z);
                _auraHolder.rotation = Quaternion.identity;
                _auraHolder.localScale = new Vector3(size * invX, size * _auraAspectY * invY, 1f);
                _auraRingTransform.localRotation = Quaternion.AngleAxis(_auraAngle, Vector3.forward);
                _auraRenderer.color = new Color(_auraCurrentColor.r, _auraCurrentColor.g, _auraCurrentColor.b, alpha);
                _auraRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
                _auraRenderer.sortingOrder = _parentRenderer.sortingOrder - 1;
            }
        }

        if (_fireGlowRenderer && _fireGlowTransform)
        {
            float glowAlpha = _fireUnderGlowColor.a * _fireGlowAlpha * _parentRenderer.color.a;
            bool glowVisible = parentVisible && glowAlpha > 0.01f;
            _fireGlowRenderer.enabled = glowVisible;
            if (glowVisible)
            {
                float pulse = 1f + Mathf.Sin(_bobTime * 5.2f) * 0.08f;
                float gx = 0.86f * pulse * _liftScale;
                float gy = 0.62f * pulse * _liftScale;
                float y = _groundPosition.y + (_appliedLift - 0.16f) * _liftScale;
                _fireGlowTransform.position = new Vector3(_groundPosition.x, y, _groundPosition.z);
                _fireGlowTransform.rotation = Quaternion.identity;
                _fireGlowTransform.localScale = new Vector3(gx * invX, gy * invY, 1f);
                _fireGlowRenderer.color = new Color(_fireUnderGlowColor.r, _fireUnderGlowColor.g, _fireUnderGlowColor.b, glowAlpha);
                _fireGlowRenderer.sortingLayerID = _parentRenderer.sortingLayerID;
                _fireGlowRenderer.sortingOrder = _parentRenderer.sortingOrder - 1;
            }
        }
    }

    /// <summary>마법 링과 열기 글로우 렌더러를 즉시 숨깁니다.</summary>
    private void HideAuraAndGlow()
    {
        if (_auraRenderer) _auraRenderer.enabled = false;
        if (_fireGlowRenderer) _fireGlowRenderer.enabled = false;
    }

    /// <summary>현재 함정 종류에 맞는 마력·불티·반짝임 입자를 무할당으로 방출합니다.</summary>
    /// <param name="deltaTime">경과 시간(초)입니다.</param>
    private void EmitTrapParticles(float deltaTime)
    {
        if (!_particles || !_parentRenderer || !_active || !_parentRenderer.enabled || !HasMagicAura(_currentTrap))
        {
            _emitAccumulator = 0f;
            return;
        }

        float rate = _currentTrap switch
        {
            InteractionPiece.Hole => _holeEmitRate,
            InteractionPiece.Pit => _firePitEmitRate,
            InteractionPiece.Puddle => _puddleEmitRate,
            InteractionPiece.Spikes => _spikesEmitRate,
            _ => 0f
        };
        if (rate <= 0f) return;

        _emitAccumulator += rate * deltaTime;
        int count = Mathf.Min(4, Mathf.FloorToInt(_emitAccumulator));
        if (count <= 0) return;
        _emitAccumulator -= count;

        for (int i = 0; i < count; i++) EmitSingleParticle(_currentTrap);
    }

    /// <summary>지정한 함정에 맞는 단일 입자 파라미터를 구성해 1개 방출합니다.</summary>
    /// <param name="trap">입자 성격을 결정할 함정 종류입니다.</param>
    private void EmitSingleParticle(InteractionPiece trap)
    {
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float rx = Mathf.Cos(angle) * Random.Range(0.10f, 0.30f) * _liftScale;
        float ry = Mathf.Sin(angle) * Random.Range(0.04f, 0.13f) * _liftScale;

        switch (trap)
        {
            case InteractionPiece.Hole:
                ep.position = new Vector3(_groundPosition.x + rx, _groundPosition.y + (_auraOffsetY + 0.04f) * _liftScale + ry, _groundPosition.z);
                ep.velocity = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(0.36f, 0.66f), 0f);
                ep.startSize = Random.Range(0.065f, 0.105f) * _liftScale;
                ep.startLifetime = Random.Range(0.65f, 1.05f);
                ep.startColor = Color.Lerp(_holeParticleColorA, _holeParticleColorB, Random.value);
                break;

            case InteractionPiece.Pit:
                ep.position = new Vector3(_groundPosition.x + rx * 1.15f, _groundPosition.y + (_auraOffsetY - 0.02f) * _liftScale + ry, _groundPosition.z);
                ep.velocity = new Vector3(Random.Range(-0.24f, 0.24f), Random.Range(0.58f, 1.05f), 0f);
                ep.startSize = Random.Range(0.055f, 0.095f) * _liftScale;
                ep.startLifetime = Random.Range(0.45f, 0.78f);
                ep.startColor = Color.Lerp(_fireParticleColorA, _fireParticleColorB, Random.value);
                break;

            case InteractionPiece.Puddle:
                ep.position = new Vector3(_groundPosition.x + rx * 1.05f, _groundPosition.y + (_auraOffsetY + 0.04f) * _liftScale + ry, _groundPosition.z);
                ep.velocity = new Vector3(Random.Range(-0.16f, 0.16f), Random.Range(0.24f, 0.52f), 0f);
                ep.startSize = Random.Range(0.055f, 0.090f) * _liftScale;
                ep.startLifetime = Random.Range(0.50f, 0.85f);
                ep.startColor = Color.Lerp(_puddleParticleColorA, _puddleParticleColorB, Random.value);
                break;

            case InteractionPiece.Spikes:
                ep.position = new Vector3(_groundPosition.x + rx * 1.10f, _groundPosition.y + (_auraOffsetY + 0.08f) * _liftScale + ry, _groundPosition.z);
                ep.velocity = new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(0.18f, 0.44f), 0f);
                ep.startSize = Random.Range(0.060f, 0.100f) * _liftScale;
                ep.startLifetime = Random.Range(0.45f, 0.80f);
                ep.startColor = Color.Lerp(_spikesParticleColorA, _spikesParticleColorB, Random.value);
                break;

            default:
                return;
        }

        _particles.Emit(ep, 1);
    }

    /// <summary>외곽 링과 회전이 드러나는 8분할 룬 점선·내부 글로우를 가진 마법 링 스프라이트를 1회 생성합니다.</summary>
    /// <returns>1×1 월드 유닛 크기의 프로시저럴 마법 부유 링 스프라이트입니다.</returns>
    private static Sprite ResolveAuraSprite()
    {
        if (_sharedAuraSprite) return _sharedAuraSprite;

        _sharedAuraTexture = new Texture2D(AuraTextureSize, AuraTextureSize, TextureFormat.RGBA32, false)
        {
            name = "TrapMagicAuraTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float center = (AuraTextureSize - 1) * 0.5f;
        float radius = center - 1f;
        var pixels = new Color32[AuraTextureSize * AuraTextureSize];

        for (int y = 0; y < AuraTextureSize; y++)
        for (int x = 0; x < AuraTextureSize; x++)
        {
            float dx = (x - center) / radius;
            float dy = (y - center) / radius;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float theta = Mathf.Atan2(dy, dx);

            // 선명한 외곽 마법 링 + 부드러운 블룸
            float outerCore = SmoothFalloff(Mathf.Abs(dist - 0.84f), 0.085f);
            float outerBloom = SmoothFalloff(Mathf.Abs(dist - 0.84f), 0.20f) * 0.38f;
            // 회전감이 느껴지는 8분할 내부 마법 점선 링
            float dash = Mathf.InverseLerp(-0.15f, 0.45f, Mathf.Sin(theta * 8f));
            float innerRune = SmoothFalloff(Mathf.Abs(dist - 0.62f), 0.065f) * dash * 0.72f;
            // 은은한 중앙 부유 코어 글로우
            float coreGlow = SmoothFalloff(dist, 0.68f) * 0.26f;

            float alpha = Mathf.Clamp01(Mathf.Max(outerCore, outerBloom) + innerRune + coreGlow);
            byte a = (byte)Mathf.RoundToInt(alpha * 255f);
            pixels[y * AuraTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedAuraTexture.SetPixels32(pixels);
        _sharedAuraTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _sharedAuraSprite = Sprite.Create(_sharedAuraTexture,
            new Rect(0f, 0f, AuraTextureSize, AuraTextureSize),
            new Vector2(0.5f, 0.5f), AuraTextureSize);
        _sharedAuraSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedAuraSprite;
    }

    /// <summary>부드러운 방사형 열기 반사 글로우 스프라이트를 1회 생성해 공유합니다.</summary>
    /// <returns>1×1 월드 유닛 크기의 프로시저럴 글로우 스프라이트입니다.</returns>
    private static Sprite ResolveGlowSprite()
    {
        if (_sharedGlowSprite) return _sharedGlowSprite;

        _sharedGlowTexture = new Texture2D(GlowTextureSize, GlowTextureSize, TextureFormat.RGBA32, false)
        {
            name = "TrapUnderGlowTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float center = (GlowTextureSize - 1) * 0.5f;
        float radius = center - 1f;
        var pixels = new Color32[GlowTextureSize * GlowTextureSize];

        for (int y = 0; y < GlowTextureSize; y++)
        for (int x = 0; x < GlowTextureSize; x++)
        {
            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
            float falloff = SmoothFalloff(dist, 1f);
            byte a = (byte)Mathf.RoundToInt(falloff * falloff * 255f);
            pixels[y * GlowTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedGlowTexture.SetPixels32(pixels);
        _sharedGlowTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        _sharedGlowSprite = Sprite.Create(_sharedGlowTexture,
            new Rect(0f, 0f, GlowTextureSize, GlowTextureSize),
            new Vector2(0.5f, 0.5f), GlowTextureSize);
        _sharedGlowSprite.hideFlags = HideFlags.HideAndDontSave;
        return _sharedGlowSprite;
    }

    /// <summary>마력·불티·반짝임에 공통으로 어울리는 부드러운 4방향 별빛 입자 텍스처를 1회 생성합니다.</summary>
    /// <returns>파티클 머티리얼에 연결할 소프트 스파클 텍스처입니다.</returns>
    private static Texture2D ResolveSparkTexture()
    {
        if (_sharedSparkTexture) return _sharedSparkTexture;

        _sharedSparkTexture = new Texture2D(GlowTextureSize, GlowTextureSize, TextureFormat.RGBA32, false)
        {
            name = "TrapSparkParticleTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float center = (GlowTextureSize - 1) * 0.5f;
        float radius = center - 1f;
        var pixels = new Color32[GlowTextureSize * GlowTextureSize];

        for (int y = 0; y < GlowTextureSize; y++)
        for (int x = 0; x < GlowTextureSize; x++)
        {
            float dx = Mathf.Abs(x - center) / radius;
            float dy = Mathf.Abs(y - center) / radius;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float core = SmoothFalloff(dist, 0.72f);
            float star = SmoothFalloff(dx + dy * 2.6f, 0.95f) * 0.45f + SmoothFalloff(dy + dx * 2.6f, 0.95f) * 0.45f;
            float alpha = Mathf.Clamp01(core + star);
            byte a = (byte)Mathf.RoundToInt(alpha * 255f);
            pixels[y * GlowTextureSize + x] = new Color32(255, 255, 255, a);
        }

        _sharedSparkTexture.SetPixels32(pixels);
        _sharedSparkTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        return _sharedSparkTexture;
    }

    /// <summary>거리값이 0에서 width로 커질수록 1에서 0으로 부드럽게 감쇠하는 값을 반환합니다.</summary>
    private static float SmoothFalloff(float distance, float width)
    {
        float u = Mathf.InverseLerp(width, 0f, distance);
        return u * u * (3f - 2f * u);
    }

    #endregion
}
