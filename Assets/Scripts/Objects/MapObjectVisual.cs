using System;
using System.Collections;
using UnityEngine;
using static MapObjectAnimationType;

/// <summary>맵 오브젝트 하나의 대기, 등장, 퇴장과 대여 사이의 표시 복구를 담당합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class MapObjectVisual : MonoBehaviour
{
    #region Constants and Fields

    // 모든 컨트롤러가 같은 기본 레이어와 상태 이름을 사용합니다.
    private static readonly int[] StateIds = Array.ConvertAll(
        (MapObjectAnimationType[])Enum.GetValues(typeof(MapObjectAnimationType)),
        state => Animator.StringToHash("Base Layer." + state));
    // 첫 활성화보다 대여가 먼저 호출될 수 있어 두 경로에서 함께 초기화합니다.
    private SpriteRenderer _renderer;
    private Animator _animator;
    private Sprite _sprite;
    private Color _color;
    // 코드 연출이 바꾼 좌표만 복구해 일반 배치와 면 전환에 간섭하지 않습니다.
    private bool _offsetApplied;
    private Vector3 _position;
    private Vector3 _scale;
    // 바위의 침강은 클립의 크기와 색상을 유지하고 충돌 위치만 보정합니다.
    private AnimationCurve _sinkCurve;
    // 충돌 시점에 바위 그림의 아래 방향을 부모 좌표로 변환한 이동 벡터입니다.
    private Vector3 _sinkTravel;

    #endregion

    #region Public Properties

    /// <summary>현재 컨트롤러가 스프라이트를 갱신하는지 나타냅니다.</summary>
    public bool IsAnimating => _animator && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController;

    /// <summary>소멸·퇴장 연출이 재생 중이거나 마지막 퇴장 프레임에 머물러 있으면 true입니다.</summary>
    internal bool IsExiting { get; private set; }

    #endregion

    #region Public Methods

    /// <summary>진행 중인 콜백을 취소하고 다음 배치에 필요한 초기 상태를 복원합니다.</summary>
    public void ResetVisual()
    {
        Cache();
        Cancel();
        IsExiting = false;
        if (_animator)
        {
            _animator.speed = 1f;
            if (IsAnimating && _animator.isInitialized) _animator.Rebind();
        }
        _renderer.color = _color;
        _renderer.sprite = _sprite;
    }

    /// <summary>대기 클립이 없으면 프리팹의 정지 그림으로 돌아갑니다.</summary>
    public void PlayIdle()
    {
        Cache();
        Cancel();
        IsExiting = false;
        if (!PlayState(Idle) && !PlayState(DefaultPose)) ShowSprite();
    }

    /// <summary>면 전환 중인 투명도를 유지하며 이동 가능 표시를 갱신합니다.</summary>
    /// <param name="mobile">바람으로 밀 수 있게 된 장애물이면 true입니다.</param>
    public void SetMobile(bool mobile)
    {
        Cache();
        var tint = mobile ? new Color(0.55f, 1f, 0.75f) : _color;
        tint.a = _renderer.color.a;
        _renderer.color = tint;
    }

    /// <summary>등장 후 대기 상태로 돌아갑니다.</summary>
    /// <param name="type">생성, 성장 또는 채우기 상태입니다.</param>
    /// <param name="seconds">재생 시간입니다. 0초 이하면 즉시 완료합니다.</param>
    /// <param name="onComplete">정상 완료 후 호출합니다.</param>
    public void PlaySpawn(MapObjectAnimationType type, float seconds, Action onComplete = null)
        => Begin(type, seconds, true, onComplete);

    /// <summary>퇴장 완료 후 호출자가 오브젝트를 반환할 때까지 마지막 모습을 유지합니다.</summary>
    /// <param name="type">퇴장 클립이나 원소 소멸, 구멍 낙하 중 하나입니다.</param>
    /// <param name="seconds">초 단위 재생 시간입니다.</param>
    /// <param name="onComplete">정상 완료 시 한 번만 호출하며 취소 시 폐기합니다.</param>
    public void PlayExit(MapObjectAnimationType type, float seconds, Action onComplete = null)
        => Begin(type, seconds, false, onComplete);

    /// <summary>함정의 소멸 중심에 맞춰 바위 침강 클립을 재생합니다.</summary>
    /// <param name="seconds">함정과 공유하는 퇴장 시간(초)입니다.</param>
    /// <param name="distance">그림 아래 방향으로 이동할 최대 거리입니다.</param>
    /// <param name="curve">진행률별 이동 비율입니다. 없으면 클립만 재생합니다.</param>
    internal void PlayRockSink(float seconds, float distance, AnimationCurve curve)
        => Begin(Sink, seconds, false, null, curve, distance);

    /// <summary>누적 오차가 생기지 않도록 매번 충돌 위치에서 침강 위치를 계산합니다.</summary>
    /// <param name="progress">함정과 바위의 공통 퇴장 진행률입니다.</param>
    internal void SampleRockSink(float progress)
    {
        if (_sinkCurve == null) return;
        transform.localPosition = _position + _sinkTravel * Mathf.Clamp01(_sinkCurve.Evaluate(progress));
    }

    #endregion

    #region Private Methods

    /// <summary>프리팹의 기본 외형과 선택적 Animator를 한 번만 확보합니다.</summary>
    private void Cache()
    {
        if (_renderer) return;
        _renderer = GetComponent<SpriteRenderer>();
        _animator = GetComponent<Animator>();
        _sprite = _renderer.sprite;
        _color = _renderer.color;
    }

    /// <summary>이전 연출만 취소하고 현재 이동 좌표를 보존합니다.</summary>
    private void Cancel()
    {
        StopAllCoroutines();
        ResetRockSink();
        if (!_offsetApplied) return;
        transform.localPosition = _position;
        transform.localScale = _scale;
        var color = _renderer.color;
        color.a = _color.a;
        _renderer.color = color;
        _offsetApplied = false;
    }

    /// <summary>클립이 없을 때 이전 상태가 기본 그림을 덮어쓰지 않게 합니다.</summary>
    private void ShowSprite()
    {
        if (_animator) _animator.enabled = false;
        _renderer.sprite = _sprite;
    }

    /// <summary>실제 클립이 배정된 상태만 첫 프레임부터 재생합니다.</summary>
    /// <param name="type">공통 상태 이름입니다.</param>
    /// <returns>클립이 연결된 경우에만 true입니다.</returns>
    private bool PlayState(MapObjectAnimationType type)
    {
        if (!_animator || !_animator.runtimeAnimatorController || !isActiveAndEnabled) return false;
        _animator.enabled = true;
        int id = StateIds[(int)type];
        if (!_animator.HasState(0, id)) return false;
        _animator.speed = 1f;
        _animator.Play(id, 0, 0f);
        _animator.Update(0f);
        return _animator.GetCurrentAnimatorClipInfoCount(0) > 0;
    }

    /// <summary>침강이 끝나거나 중단되면 충돌 위치를 복구하고 곡선 참조를 해제합니다.</summary>
    private void ResetRockSink()
    {
        if (_sinkCurve == null) return;
        transform.localPosition = _position;
        _sinkCurve = null;
    }

    /// <summary>클립이 없거나 재생할 시간이 없으면 호출을 지연하지 않습니다.</summary>
    /// <param name="type">요청한 연출입니다.</param>
    /// <param name="seconds">재생할 초 단위 시간입니다.</param>
    /// <param name="spawn">완료 후 대기로 돌아갈지 지정합니다.</param>
    /// <param name="complete">완료 통지입니다.</param>
    /// <param name="sinkCurve">바위 침강에만 적용할 이동 곡선입니다.</param>
    /// <param name="sinkDistance">침강 시 아래 방향 최대 이동 거리입니다.</param>
    private void Begin(MapObjectAnimationType type, float seconds, bool spawn, Action complete,
        AnimationCurve sinkCurve = null, float sinkDistance = 0f)
    {
        Cache();
        Cancel();
        IsExiting = !spawn;
        bool code = type == HoleFall;
        bool playable = isActiveAndEnabled && seconds > 0f;
        if (playable && !code && !PlayState(type))
        {
            // 풀, 바위 등 전용 생성 클립이 없는 경우에만 현재 그림을 펼칩니다.
            code = spawn && type == Spawn && IsAnimating;
            playable = code;
            if (code) PlayIdle();
        }
        if (!playable)
        {
            if (spawn) PlayIdle();
            else ShowSprite();
            complete?.Invoke();
            return;
        }
        if (code)
        {
            _position = transform.localPosition;
            _scale = transform.localScale;
            _offsetApplied = true;
        }
        else _animator.speed = _animator.GetCurrentAnimatorStateInfo(0).length / seconds;
        if (sinkCurve != null)
        {
            _position = transform.localPosition;
            _sinkTravel = transform.localRotation * Vector3.down * sinkDistance;
            _sinkCurve = sinkCurve;
        }
        StartCoroutine(Animate(type, seconds, spawn, complete));
    }

    /// <summary>현재 연출이 실행되는 동안에만 시간을 누적합니다.</summary>
    /// <param name="type">낙하 시에는 아래로 이동하며 사라집니다.</param>
    /// <param name="seconds">총 재생 시간입니다.</param>
    /// <param name="spawn">등장 연출이면 대기로 복귀합니다.</param>
    /// <param name="complete">재생 종료 통지입니다.</param>
    private IEnumerator Animate(MapObjectAnimationType type, float seconds, bool spawn, Action complete)
    {
        float elapsed = 0f;
        var tint = _renderer.color;
        if (_offsetApplied && spawn)
        {
            transform.localScale = Vector3.zero;
            _renderer.color = new Color(tint.r, tint.g, tint.b, 0f);
        }
        while (elapsed < seconds)
        {
            yield return null;
            if (IsAnimating && _animator.speed == 0f) continue;
            elapsed += Time.deltaTime;
            if (_sinkCurve != null) SampleRockSink(Mathf.Clamp01(elapsed / seconds));
            if (!_offsetApplied) continue;
            float t = Mathf.Clamp01(elapsed / seconds);
            float visible = spawn ? Mathf.SmoothStep(0f, 1f, t) : 1f - t;
            transform.localScale = _scale * visible;
            if (type == HoleFall) transform.localPosition = _position + Vector3.down * (0.25f * t * t);
            _renderer.color = new Color(tint.r, tint.g, tint.b, tint.a * visible);
        }
        if (spawn) PlayIdle();
        else if (IsAnimating && !_offsetApplied)
        {
            _animator.Play(StateIds[(int)type], 0, 1f);
            _animator.Update(0f);
            _animator.speed = 1f;
        }
        ResetRockSink();
        complete?.Invoke();
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>풀에서 활성화된 뒤에만 Animator 상태를 선택합니다.</summary>
    private void OnEnable() => PlayIdle();

    /// <summary>비활성화로 재생이 중단돼도 침강 위치가 다음 대여에 남지 않게 합니다.</summary>
    private void OnDisable() => ResetRockSink();

    #endregion
}
