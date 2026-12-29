using UnityEngine;

/// <summary>연속 이동과 한 칸 이동의 시간을 관리하고 큐브 전환을 진행합니다.</summary>
public sealed class Movement2D : MonoBehaviour
{
    #region Constants and Fields

    // 이동 시간과 프레임당 변위를 계산하는 속도입니다.
    [Tooltip("초당 이동할 월드 단위입니다. 0이면 새 이동을 시작하지 않습니다.")]
    [SerializeField, Min(0f)] private float _speed = 5f;
    // 입력 컴포넌트가 없을 때 사용할 기본 방향입니다.
    [SerializeField, Tooltip("입력 없이 이동하는 물체의 이동 방향")] private Vector2 _direction = Vector2.right;

    [Header("Step Movement")]
    // 일반 이동에서 연속 이동과 한 칸 이동을 구분합니다.
    [SerializeField, Tooltip("PlayerPush2D가 있으면 항상 한 칸씩 이동합니다.")] private bool _useStepMovement = true;
    // 일반 한 칸 이동의 목표 변위를 계산합니다.
    [SerializeField, Min(0.01f), Tooltip("PlayerPush2D가 있으면 한 칸은 1로 고정됩니다.")] private float _stepDistance = 1f;
    // 한 칸 이동 직후 연속 입력을 잠시 보류합니다.
    [Tooltip("다음 걸음까지 기다릴 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float _stepDelay = 0.03f;
    // 한 걸음의 경과 시간을 위치 보간 비율로 변환합니다.
    [SerializeField, Tooltip("X는 진행 시간, Y는 이동 거리의 비율입니다. (0, 0)에서 (1, 1)까지 설정하세요.")]
    private AnimationCurve _easingCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 큐브 위에서 이동 판정과 화면 전환을 담당합니다.
    [Tooltip("큐브 스테이지에서 이동할 때 해당 PlayableCubemap을 연결하세요.")]
    [SerializeField] private PlayableCubemap _map;

    // 매 프레임 이동 방향을 읽을 입력 컴포넌트입니다.
    private PlayerMoveInput _playerInput;
    // 큐브 이동 결과를 애니메이션에 반영합니다.
    private Player _player;
    // 평면에서 장애물과 상자 밀기 가능 여부를 검사합니다.
    private PlayerPush2D _playerPush;
    // 이번 걸음에 함께 이동할 상자이며 없으면 null입니다.
    private Pushable2D _movingBox;
    // 평면 이동 보간의 출발 위치입니다.
    private Vector3 _stepStart;
    // 평면 이동 완료 시 고정할 위치입니다.
    private Vector3 _stepTarget;
    // 면 회전을 포함할 수 있는 한 걸음의 총 시간(초)입니다.
    private float _stepDuration;
    // 현재 걸음의 보간에 사용한 누적 시간(초)입니다.
    private float _stepElapsed;
    // 다음 걸음을 시작하기까지 남은 시간(초)입니다.
    private float _delayRemaining;
    // 회전 중 키를 놓더라도 최초 입력으로 한 칸만 이동합니다.
    private Vector2 _pendingDirection;
    // 제자리 회전 후에만 보드의 이동 판정을 요청합니다.
    private float _turnRemaining;

    /// <summary>방향 전환 중 외부 이동과 NPC 시작을 제한합니다.</summary>
    public bool IsTurning => _turnRemaining > 0f;

    #endregion

    #region Public Methods

    /// <summary>스테이지 교체 시 이전 맵의 보간과 대기 시간을 취소합니다.</summary>
    internal void CancelMapStep()
    {
        if (_player) _player.ResetState();
        _turnRemaining = 0f;
        _pendingDirection = Vector2.zero;
        _stepDuration = 0f;
        _stepElapsed = 0f;
        _delayRemaining = 0f;
        _movingBox = null;
    }

    /// <summary>면 전환 애니메이션을 사용하는 플레이어에게 걸음 진행률을 전달합니다.</summary>
    internal void SampleEdgeStep(float progress)
    {
        if (_player) _player.SampleEdgeStep(progress);
    }

    internal void EndEdgeStep()
    {
        if (_player) _player.EndEdgeStep();
    }

    /// <summary>플레이어 넉백 연출의 기본 재생 시간(초)입니다.</summary>
    internal float KnockbackDuration => _player ? _player.KnockbackDuration : 0f;

    /// <summary>장애물을 마주보는 시선으로 플레이어 넉백 애니메이션을 시작합니다.</summary>
    /// <param name="facingScreen">플레이어가 바라볼 화면 기준 방향입니다.</param>
    /// <returns>넉백 재생 시간(초)입니다.</returns>
    internal float BeginKnockback(CubeEdge facingScreen) => _player ? _player.BeginKnockback(facingScreen) : 0f;

    /// <summary>밀기 종료와 넉백 종료 시 현재 방향을 유지한 채 대기로 복귀합니다.</summary>
    internal void EndMapMotion()
    {
        if (_player) _player.Idle();
    }

    /// <summary>연속 이동 모드에서 한 프레임만큼 이동합니다.</summary>
    /// <param name="direction">화면 기준 이동 벡터입니다.</param>
    public void Move(Vector2 direction)
    {
        var displacement = Vector2.ClampMagnitude(direction, 1f) * (_speed * Time.deltaTime);
        transform.position += (Vector3)displacement;
    }

    #endregion

    #region Private Methods

    /// <summary>목적지의 이동 가능 여부를 확인하고 한 칸 보간을 준비합니다.</summary>
    /// <param name="input">플레이어가 입력한 방향입니다.</param>
    /// <returns>한 걸음의 경로와 소요 시간을 확정했으면 true입니다.</returns>
    private bool TryBeginStep(Vector2 input)
    {
        if (input == Vector2.zero || _speed <= 0f) return false;

        _stepElapsed = 0f;
        if (_map)
        {
            var moved = _map.TryBeginStep(input, _speed, out _stepDuration);
            if (_player) _player.ShowStep(_map.ScreenDirection, moved, moved && _map.IsPushStep);
            return moved;
        }

        Vector2 offset;
        if (_playerPush)
        {
            if (!_playerPush.TryPlanStep(input, out offset, out _movingBox)) return false;
            if (_movingBox) _movingBox.BeginPush(offset);
        }
        else
        {
            if (_stepDistance <= 0f) return false;
            offset = input.normalized * _stepDistance;
        }

        _stepStart = transform.position;
        _stepTarget = _stepStart + (Vector3)offset;
        _stepDuration = Mathf.Max(0.001f, offset.magnitude / _speed);
        return true;
    }

    /// <summary>플레이어와 상자를 함께 보간하고 도착 시 표시 면을 갱신합니다.</summary>
    /// <param name="input">이동 입력입니다.</param>
    /// <param name="deltaTime">경과 시간(초)입니다.</param>
    private void UpdateStep(Vector2 input, float deltaTime)
    {
        while (deltaTime > 0f)
        {
            if (_delayRemaining > 0f)
            {
                var wait = Mathf.Min(deltaTime, _delayRemaining);
                _delayRemaining -= wait;
                deltaTime -= wait;
                if (deltaTime <= 0f) return;
            }

            if (_stepDuration == 0f)
            {
                var stepInput = input;
                if (!IsTurning && _map && _player && input != Vector2.zero && _speed > 0f)
                {
                    if (!_map.CanAcceptStep) return;
                    _turnRemaining = _player.BeginTurn(PlayableCubemap.GetScreenDirection(input));
                    if (IsTurning) _pendingDirection = input;
                }
                if (IsTurning)
                {
                    float wait = Mathf.Min(deltaTime, _turnRemaining);
                    _turnRemaining -= wait;
                    deltaTime -= wait;
                    if (IsTurning) return;
                    stepInput = _pendingDirection;
                    _pendingDirection = Vector2.zero;
                }
                if (!TryBeginStep(stepInput)) return;
            }

            var remaining = _stepDuration - _stepElapsed;
            if (deltaTime < remaining)
            {
                _stepElapsed += deltaTime;
                if (_map)
                {
                    _map.AnimateStep(_stepElapsed, _easingCurve);
                    return;
                }
                var progress = _easingCurve.Evaluate(_stepElapsed / _stepDuration);
                transform.position = Vector3.Lerp(_stepStart, _stepTarget, progress);
                if (_movingBox) _movingBox.SetProgress(progress);
                return;
            }

            if (_map) _map.FinishStep();
            else
            {
                transform.position = _stepTarget;
                if (_movingBox) _movingBox.SetProgress(1f);
                _movingBox = null;
            }
            if (_playerPush) Physics2D.SyncTransforms();
            deltaTime -= remaining;
            _stepDuration = 0f;
            _delayRemaining = _stepDelay;
        }
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>입력과 밀기 컴포넌트를 캐싱합니다.</summary>
    private void Awake()
    {
        _playerInput = GetComponent<PlayerMoveInput>();
        _player = GetComponent<Player>();
        _playerPush = GetComponent<PlayerPush2D>();
    }

    /// <summary>비활성화되면 아직 이동 판정에 들어가지 않은 회전 예약을 취소합니다.</summary>
    private void OnDisable()
    {
        EndEdgeStep();
        if (!IsTurning) return;
        _turnRemaining = 0f;
        _pendingDirection = Vector2.zero;
        if (_player) _player.Idle();
    }

    /// <summary>입력과 맵 설정에 맞는 이동 방식을 실행합니다.</summary>
    private void Update()
    {
        if (_map && (!_map.PlacementActive || _map.IsInteractionPlaying)) return;
        if (_playerInput && (_map || _useStepMovement || _playerPush))
        {
            var input = _playerInput.Direction;
            UpdateStep(input, Time.deltaTime);
            if (_map && _player && !IsTurning && _stepDuration == 0f && (input == Vector2.zero || _speed <= 0f))
                _player.Idle();
            return;
        }

        _stepDuration = 0f;
        _delayRemaining = 0f;
        Move(_playerInput ? _playerInput.Direction : _direction);
    }

    #endregion
}
