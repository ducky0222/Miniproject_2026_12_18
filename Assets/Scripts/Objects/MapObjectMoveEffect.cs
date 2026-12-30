using UnityEngine;

/// <summary>밀리는 물체 아래의 먼지 애니메이션을 한 칸 이동 진행률에 맞춰 표시합니다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ObjectShadow))]
public sealed class MapObjectMoveEffect : MonoBehaviour
{
    #region Constants and Fields

    // 반복 클립이므로 이동이 끝나면 첫 프레임으로 돌아가기 전에 숨깁니다.
    private static readonly int DustState = Animator.StringToHash("Base Layer.BaseDust");
    // 원본 256픽셀 이미지에서 먼지의 중심은 피벗보다 약 80픽셀 아래에 있습니다.
    private const float DustCenterDepth = 80f / 256f;

    // 본체와 독립된 자식 렌더러 및 애니메이터입니다.
    [SerializeField, Tooltip("같은 오브젝트의 그림자 설정을 연결합니다.")]
    private ObjectShadow _shadow;
    [SerializeField, Tooltip("MoveEffect 자식의 Animator를 연결합니다.")]
    private Animator _effectAnimator;
    [SerializeField, Tooltip("MoveEffect 자식의 SpriteRenderer를 연결합니다.")]
    private SpriteRenderer _effectRenderer;
    // 그림자를 기준으로 위치와 외형을 조정합니다.
    [SerializeField, Tooltip("밀 때 먼지를 표시합니다.")]
    private bool _enableEffect = true;
    [SerializeField, Tooltip("그림자 중심을 따릅니다. 끄면 본체 중심을 기준으로 배치합니다.")]
    private bool _followShadow = true;
    [SerializeField, Tooltip("먼지 중심에 추가할 로컬 위치 보정값입니다.")]
    private Vector2 _additionalOffset;
    [SerializeField, Min(0f), Tooltip("먼지 크기 배율입니다. 원소는 0.6, 장애물은 1을 권장합니다.")]
    private float _effectScale = 1f;
    [SerializeField, Range(0f, 1f), Tooltip("본체 투명도에 곱할 먼지 불투명도입니다.")]
    private float _effectOpacity = 1f;
    // 본체와 먼지의 앞뒤 순서를 프리팹별로 조절합니다.
    [SerializeField, Tooltip("본체 정렬 순서에 더할 값입니다. 원소는 -1, 이동 장애물은 1을 사용합니다.")]
    private int _sortingOrderOffset = -1;
    // 면 전환에 따른 표시 상태를 따라갈 본체입니다.
    private SpriteRenderer _body;

    #endregion

    #region Internal Methods

    /// <summary>실제로 밀리는 동안만 현재 이동 위치에 대응하는 프레임을 표시합니다.</summary>
    /// <param name="progress">한 칸 이동 진행률입니다. 양 끝에서는 숨깁니다.</param>
    internal void Sample(float progress)
    {
        if (progress <= 0f || progress >= 1f || !_enableEffect || !isActiveAndEnabled ||
            !_effectAnimator || !_effectRenderer || !_shadow)
        {
            Stop();
            return;
        }
        if (!_effectAnimator.gameObject.activeSelf) Play();
        SyncPosition();
        _effectAnimator.Play(DustState, 0, progress);
        _effectAnimator.Update(0f);
    }

    /// <summary>밀기 종료, 중단 또는 풀 반환 시 마지막 먼지 프레임을 숨깁니다.</summary>
    internal void Stop()
    {
        if (_effectAnimator && _effectAnimator.gameObject.activeSelf)
            _effectAnimator.gameObject.SetActive(false);
    }

    #endregion

    #region Private Methods

    /// <summary>자식의 자동 재생을 멈추고 이동 진행률로만 제어합니다.</summary>
    private void Play()
    {
        if (!_body) _body = GetComponent<SpriteRenderer>();
        _effectAnimator.gameObject.SetActive(true);
        _effectAnimator.speed = 0f;
    }

    /// <summary>그림자의 타원 비율은 상속하지 않고 먼지 그림의 중심만 지면에 맞춥니다.</summary>
    private void SyncPosition()
    {
        var offset = (_followShadow ? _shadow.Offset : Vector2.zero) + _additionalOffset;
        var target = _effectAnimator.transform;
        // 원소처럼 그림자와 정렬 순서가 같을 때도 먼지가 앞에 보이도록 합니다.
        target.localPosition = new Vector3(offset.x, offset.y + DustCenterDepth * _effectScale, -0.01f);
        target.localScale = new Vector3(_effectScale, _effectScale, 1f);
        _effectRenderer.sortingLayerID = _body.sortingLayerID;
        _effectRenderer.sortingOrder = _body.sortingOrder + _sortingOrderOffset;
        _effectRenderer.enabled = _body.enabled;
        _effectRenderer.color = new Color(1f, 1f, 1f, _body.color.a * _effectOpacity);
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>면이 숨겨질 때 풀 반환 여부와 무관하게 먼지를 정리합니다.</summary>
    private void OnDisable() => Stop();

    #endregion
}
