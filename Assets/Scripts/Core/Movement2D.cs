using UnityEngine;

/// <summary>연속 이동과 한 칸 이동의 시간을 관리하고 큐브 전환을 진행합니다.</summary>
public sealed class Movement2D : MonoBehaviour
{
    #region Constants and Fields

    [SerializeField, Min(0f)] private float _speed = 5f;
    [SerializeField, Tooltip("입력 없이 이동하는 물체의 이동 방향")] private Vector2 _direction = Vector2.right;

    [Header("Step Movement")]
    [SerializeField, Tooltip("PlayerPush2D가 있으면 항상 한 칸씩 이동합니다.")] private bool _useStepMovement = true;
    [SerializeField, Min(0.01f), Tooltip("PlayerPush2D가 있으면 한 칸은 1로 고정됩니다.")] private float _stepDistance = 1f;
    [SerializeField, Min(0f)] private float _stepDelay = 0.03f;
    [SerializeField, Tooltip("X는 진행 시간, Y는 이동 거리의 비율입니다. (0, 0)에서 (1, 1)까지 설정하세요.")]
    private AnimationCurve _easingCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField] private PlayableCubeMap _map;

    private PlayerMoveInput _playerInput;
    private Player _player;
    private PlayerPush2D _playerPush;
    private Pushable2D _movingBox;
    private Vector3 _stepStart;
    private Vector3 _stepTarget;
    private float _stepDuration;
    private float _stepElapsed;
    private float _delayRemaining;

    #endregion

    #region Public Methods

    /// <summary>스테이지 교체 시 이전 맵의 보간과 대기 시간을 취소합니다.</summary>
    internal void CancelMapStep()
    {
        if (_player) _player.ResetState();
        _stepDuration = 0f;
        _stepElapsed = 0f;
        _delayRemaining = 0f;
        _movingBox = null;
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

            if (_stepDuration == 0f && !TryBeginStep(input)) return;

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

    /// <summary>입력과 맵 설정에 맞는 이동 방식을 실행합니다.</summary>
    private void Update()
    {
        if (_playerInput && (_map || _useStepMovement || _playerPush))
        {
            var input = _playerInput.Direction;
            UpdateStep(input, Time.deltaTime);
            if (_map && _player && _stepDuration == 0f && (input == Vector2.zero || _speed <= 0f))
                _player.Idle();
            return;
        }

        _stepDuration = 0f;
        _delayRemaining = 0f;
        Move(_playerInput ? _playerInput.Direction : _direction);
    }

    #endregion
}
