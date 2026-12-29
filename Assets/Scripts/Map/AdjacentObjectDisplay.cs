using UnityEngine;

/// <summary>인접면 관찰자가 확정한 20개 줄의 대상을 월드 공간에 반투명하게 표시합니다.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayableCubemap))]
public sealed class AdjacentObjectDisplay : MonoBehaviour
{
    #region Constants and Fields

    // 기본 카메라의 화면 위아래에 남는 폭은 각각 0.875칸입니다.
    private const float Margin = 0.875f;

    // 원본 크기를 유지하는 비율이며 한 칸보다 큰 스프라이트도 표시 영역 안에 맞춥니다.
    [Tooltip("표시 크기 비율입니다. 0.8이면 한 칸짜리 오브젝트는 1920×1080에서 128px입니다.")]
    [SerializeField, Range(0.1f, 1f)] private float _displayScale = 0.8f;
    // 월드 좌표 한 단위가 타일 한 칸입니다.
    [Tooltip("맵 경계와 표시 영역 사이 간격입니다. 0.0375칸은 기준 화면에서 6px입니다.")]
    [SerializeField, Range(0f, 0.15f)] private float _edgeGap = 0.0375f;
    // 가로축은 경계까지의 거리, 세로축은 원본 알파에 곱할 비율입니다.
    [Tooltip("1~5칸 거리에 따른 불투명도입니다. 값이 클수록 진하게 보입니다.")]
    [SerializeField] private AnimationCurve _opacity = new(
        new Keyframe(1f, 0.70f), new Keyframe(2f, 0.55f), new Keyframe(3f, 0.40f),
        new Keyframe(4f, 0.30f), new Keyframe(5f, 0.20f));

    // 맵을 회전할 때 면 루트와 독립적으로 유지하는 표시 전용 자식입니다.
    private Transform _root;
    // 상·우·하·좌 각 5개를 생성한 뒤 같은 렌더러를 재사용합니다.
    private readonly SpriteRenderer[] _slots = new SpriteRenderer[AdjacentObjectScanner.SlotCount];
    // 표시 대상과 이벤트는 같은 맵에서만 가져옵니다.
    private PlayableCubemap _map;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>맵과 같은 레이어에 스프라이트만 있는 슬롯을 한 번 생성합니다.</summary>
    private void Awake()
    {
        _map = GetComponent<PlayableCubemap>();
        _root = new GameObject("AdjacentObjectRoot").transform;
        _root.SetParent(transform, false);
        _root.gameObject.layer = gameObject.layer;
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = new GameObject($"{(CubeEdge)(i / StageData.FaceSize)}_{i % StageData.FaceSize}");
            slot.layer = gameObject.layer;
            slot.transform.SetParent(_root, false);
            _slots[i] = slot.AddComponent<SpriteRenderer>();
            _slots[i].enabled = false;
        }
    }

    /// <summary>먼저 확정된 보드도 표시할 수 있도록 구독 직후 현재 결과를 읽습니다.</summary>
    private void OnEnable()
    {
        _map.AdjacentObjects.Changed += Refresh;
        Refresh();
    }

    /// <summary>비활성 상태에서는 갱신을 중단하고 모든 슬롯을 숨깁니다.</summary>
    private void OnDisable()
    {
        if (_map) _map.AdjacentObjects.Changed -= Refresh;
        if (_root) _root.gameObject.SetActive(false);
    }

    /// <summary>컴포넌트만 제거할 때도 표시용 자식이 남지 않게 합니다.</summary>
    private void OnDestroy()
    {
        if (_root) Destroy(_root.gameObject);
    }

    #endregion

    #region Private Methods

    /// <summary>관찰 결과 변경 또는 플레이 중 인스펙터의 수동 적용 요청에만 응답합니다.</summary>
    [ContextMenu("인접면 표시 설정 적용")]
    private void Refresh()
    {
        if (!_root || !isActiveAndEnabled || !_map) return;
        var hits = _map.AdjacentObjects.Hits;
        _root.gameObject.SetActive(!hits.IsEmpty);
        if (hits.IsEmpty) return;

        float gap = Mathf.Clamp(_edgeGap, 0f, 0.15f);
        float size = Mathf.Min(_displayScale, Margin - 2f * gap);
        float edge = StageData.FaceSize * 0.5f + gap + size * 0.5f;
        for (int i = 0; i < _slots.Length; i++)
        {
            var hit = hits[i];
            var source = _map.AdjacentSource(hit);
            var slot = _slots[i];
            if (!source || !source.sprite)
            {
                slot.enabled = false;
                slot.sprite = null;
                continue;
            }

            slot.sprite = source.sprite;
            slot.sharedMaterial = source.sharedMaterial;
            slot.sortingLayerID = source.sortingLayerID;
            slot.sortingOrder = source.sortingOrder;
            slot.flipX = source.flipX;
            slot.flipY = source.flipY;
            var color = source.color;
            color.a *= Mathf.Clamp01(_opacity.Evaluate(hit.Distance));
            slot.color = color;
            Fit(slot, source.transform.localScale, SlotCenter(i, edge), size);
            slot.enabled = true;
        }
    }

    /// <summary>탐색 순서에 맞춰 경계 바깥에서 각 행 또는 열의 중앙을 구합니다.</summary>
    /// <param name="index">관찰자의 0부터 시작하는 슬롯 번호입니다.</param>
    /// <param name="edge">맵 중심에서 표시 영역 중심까지의 거리입니다.</param>
    /// <returns>표시 루트 기준 로컬 좌표입니다.</returns>
    private static Vector3 SlotCenter(int index, float edge)
    {
        float line = index % StageData.FaceSize - (StageData.FaceSize - 1) * 0.5f;
        return (CubeEdge)(index / StageData.FaceSize) switch
        {
            CubeEdge.North => new Vector3(line, edge),
            CubeEdge.East => new Vector3(edge, line),
            CubeEdge.South => new Vector3(line, -edge),
            _ => new Vector3(-edge, line)
        };
    }

    /// <summary>원본의 종횡비와 반전을 유지하고 피벗 대신 실제 스프라이트 중심을 정렬합니다.</summary>
    /// <param name="slot">표시용 렌더러입니다.</param>
    /// <param name="scale">원본의 로컬 배율입니다.</param>
    /// <param name="center">슬롯의 중심입니다.</param>
    /// <param name="size">최대 크기이자 원본에 적용할 축소 비율입니다.</param>
    private static void Fit(SpriteRenderer slot, Vector3 scale, Vector3 center, float size)
    {
        var bounds = slot.sprite.bounds;
        float width = bounds.size.x * Mathf.Abs(scale.x);
        float height = bounds.size.y * Mathf.Abs(scale.y);
        float ratio = size / Mathf.Max(1f, Mathf.Max(width, height));
        var offset = bounds.center;
        if (slot.flipX) offset.x = -offset.x;
        if (slot.flipY) offset.y = -offset.y;
        scale = new Vector3(scale.x * ratio, scale.y * ratio, 1f);
        slot.transform.localScale = scale;
        slot.transform.localPosition = center - Vector3.Scale(offset, scale);
    }

    #endregion
}
