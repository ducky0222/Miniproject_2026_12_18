using UnityEngine;

/// <summary>
/// 실제로 이동하는 게임 오브젝트가 이 클래스를 컴포넌트를 가지고 있어야 한다.
/// </summary>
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

    private PlayerMoveInput _playerInput;
    private PlayerPush2D _playerPush;
    private Pushable2D _movingBox;
    private Vector3 _stepStart;
    private Vector3 _stepTarget;
    private float _stepDuration;
    private float _stepElapsed;
    private float _delayRemaining;

    #endregion

    #region Public Methods

    public void Move(Vector2 direction)
    {
        var displacement = Vector2.ClampMagnitude(direction, 1f) * (_speed * Time.deltaTime);
        transform.position += (Vector3)displacement;
    }

    #endregion

    #region Private Methods

    private bool TryBeginStep(Vector2 input)
    {
        if (input == Vector2.zero || _speed <= 0f) return false;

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
        _stepElapsed = 0f;
        return true;
    }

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
                var progress = _easingCurve.Evaluate(_stepElapsed / _stepDuration);
                transform.position = Vector3.Lerp(_stepStart, _stepTarget, progress);
                if (_movingBox) _movingBox.SetProgress(progress);
                return;
            }

            transform.position = _stepTarget;
            if (_movingBox) _movingBox.SetProgress(1f);
            _movingBox = null;
            if (_playerPush) Physics2D.SyncTransforms();
            deltaTime -= remaining;
            _stepDuration = 0f;
            _delayRemaining = _stepDelay;
        }
    }

    #endregion

    #region MonoBehaviour Methods

    private void Awake()
    {
        _playerInput = GetComponent<PlayerMoveInput>();
        _playerPush = GetComponent<PlayerPush2D>();
    }

    private void Update()
    {
        if (_playerInput && (_useStepMovement || _playerPush))
        {
            UpdateStep(_playerInput.Direction, Time.deltaTime);
            return;
        }

        _stepDuration = 0f;
        _delayRemaining = 0f;
        Move(_playerInput ? _playerInput.Direction : _direction);
    }

    #endregion
}
