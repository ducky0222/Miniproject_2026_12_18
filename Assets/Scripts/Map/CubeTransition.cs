using UnityEngine;

/// <summary>두 면을 직각으로 맞물려 회전시키고 오브젝트의 화면 방향과 명암을 보정합니다.</summary>
[DisallowMultipleComponent]
public sealed class CubeTransition : MonoBehaviour
{
    #region Constants and Fields

    // 회전 중심을 정하는 큐브 한 변 길이의 절반입니다.
    private const float _RADIUS = StageData.FaceSize * 0.5f;
    // 걸음 중 면 회전에 배정할 시간입니다.
    [Tooltip("90도 회전에 걸리는 시간(초)입니다. 최소 0.01초입니다.")]
    [SerializeField, Min(0.01f)] private float _rotationDuration = 0.35f;
    // 회전 중 각도 변화를 조절합니다.
    [Tooltip("정규화한 시간에 따른 회전 진행률을 설정하세요.")]
    [SerializeField] private AnimationCurve _rotationCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    // 전환 중 큐브가 작아지는 정도를 정합니다.
    [Tooltip("전환 중 적용할 크기 비율입니다. 1이면 원래 크기를 유지합니다.")]
    [SerializeField, Range(0.6f, 1f)] private float _transitionScale = 0.85f;
    // 회전 시 면의 노출 정도에 따라 밝기를 조정합니다.
    [Tooltip("면이 기울어질 때 음영을 적용하려면 켜세요.")]
    [SerializeField] private bool _enableFaceShading = true;
    // 음영으로 색이 지나치게 어두워지는 것을 막습니다.
    [Tooltip("음영 적용 시 유지할 최소 밝기 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _minimumBrightness = 0.65f;
    // 회전 중 오브젝트의 표시 방향을 보정합니다.
    [Tooltip("오브젝트가 화면에서 똑바로 보이도록 하려면 켜세요.")]
    [SerializeField] private bool _keepObjectsUpright = true;
    // 면의 노출 정도를 오브젝트 알파로 변환합니다.
    [Tooltip("X는 면의 가시성, Y는 불투명도 비율입니다.")]
    [SerializeField] private AnimationCurve _objectFade = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 면 음영을 계산할 때 기준으로 삼는 타일과 원래 색상입니다.
    private readonly (SpriteRenderer Sprite, Color Color)[] _tiles = new (SpriteRenderer, Color)[StageData.CellCount];
    // 전환 중 투명도를 변경할 렌더러와 기준 색상입니다.
    private readonly (SpriteRenderer Sprite, Color Color)[] _objects = new (SpriteRenderer, Color)[StageData.CellCount];
    // 회전하면서 화면에서 사라질 면입니다.
    private Transform _outgoing;
    // 회전 후 정면이 될 면입니다.
    private Transform _incoming;
    // 화면 이동 방향에 수직인 회전축입니다.
    private Vector3 _axis;
    // 두 면이 만나는 지점에서 플레이어가 따라갈 로컬 위치입니다.
    private Vector3 _edge;
    // 회전 전 출발 면의 로컬 회전값입니다.
    private Quaternion _from;
    // 진입 방향을 반영한 도착 면의 최종 로컬 회전값입니다.
    private Quaternion _to;
    // 출발 면의 렌더러 범위를 찾는 면 번호입니다.
    private int _source;
    // 도착 면의 렌더러 범위를 찾는 면 번호입니다.
    private int _destination;

    #endregion

    #region Public Properties

    /// <summary>이동 시간 계산에 사용할 회전 시간이며 최소 0.01초입니다.</summary>
    public float Duration => Mathf.Max(0.01f, _rotationDuration);

    #endregion

    #region Public Methods

    /// <summary>재배치 전에 회전 중인 면과 바닥 색상을 복원하고 이전 참조를 비웁니다.</summary>
    public void ResetStage()
    {
        _incoming = null;
        _outgoing = null;
        for (int i = 0; i < _tiles.Length; i++)
        {
            var (tile, color) = _tiles[i];
            if (tile) tile.color = color;
            _objects[i] = default;
        }
    }

    /// <summary>스테이지 생성 시 각 칸의 렌더러와 원본 색상을 저장합니다.</summary>
    /// <param name="index">전체 칸 번호입니다.</param>
    /// <param name="tile">바닥 렌더러입니다.</param>
    /// <param name="item">배치한 오브젝트의 렌더러입니다. 빈칸이면 null입니다.</param>
    public void Register(int index, SpriteRenderer tile, SpriteRenderer item)
    {
        _tiles[index] = (tile, tile.color);
        _objects[index] = item ? (item, item.color) : default;
    }

    /// <summary>배치한 오브젝트의 렌더러를 새 칸으로 옮기고 정면 방향을 맞춥니다.</summary>
    /// <param name="source">출발 칸입니다.</param>
    /// <param name="target">도착 칸입니다.</param>
    public void MoveObject(int source, int target)
    {
        _objects[target] = _objects[source];
        _objects[source] = default;
        SetObject(target, 1f);
    }

    /// <summary>화면 방향에 수직인 회전축과 양쪽 면의 기준 자세를 저장합니다.</summary>
    /// <param name="plan">모서리를 지나는 이동입니다.</param>
    /// <param name="faces">면 번호 순서의 루트입니다.</param>
    /// <param name="orientation">도착 면을 정면에서 본 회전 상태입니다.</param>
    /// <param name="direction">화면 기준 이동 방향입니다.</param>
    /// <param name="start">맵 원점 기준 플레이어 출발점입니다.</param>
    public void Prepare(CubeMovePlan plan, Transform[] faces, CubeOrientation orientation,
        Vector3 direction, Vector3 start)
    {
        _source = (int)CubeBoard.FaceOf(plan.Start);
        _destination = (int)CubeBoard.FaceOf(plan.Target);
        _outgoing = faces[_source];
        _incoming = faces[_destination];
        _axis = Vector3.Cross(Vector3.forward, direction);
        _edge = start + direction * 0.5f;
        _from = _outgoing.localRotation;
        _to = Quaternion.AngleAxis(-90f * orientation.QuarterTurns, Vector3.forward);
    }

    /// <summary>공유 모서리 양쪽의 면을 투영하고 플레이어가 따라갈 월드 위치를 반환합니다.</summary>
    /// <param name="progress">회전 구간의 정규화 시간입니다.</param>
    /// <returns>회전 중 플레이어가 따라갈 모서리의 월드 위치입니다.</returns>
    public Vector3 Rotate(float progress)
    {
        var t = Mathf.Clamp01(_rotationCurve.Evaluate(progress));
        var angle = t * 90f;
        var scale = Mathf.Lerp(1f, _transitionScale, Mathf.Sin(t * Mathf.PI));
        var turn = Quaternion.AngleAxis(angle, _axis);
        var next = Quaternion.AngleAxis(angle - 90f, _axis);
        Pose(_outgoing, _source, turn, _from, scale, Mathf.Cos(angle * Mathf.Deg2Rad));
        Pose(_incoming, _destination, next, _to, scale, Mathf.Sin(angle * Mathf.Deg2Rad));
        _incoming.gameObject.SetActive(true);

        var center = Vector3.forward * _RADIUS;
        return transform.TransformPoint(center + turn * ((_edge - center) * scale));
    }

    /// <summary>회전한 면을 정면에 고정하고 이전 면의 임시 변환과 명암을 복원합니다.</summary>
    public void Complete()
    {
        _outgoing.gameObject.SetActive(false);
        Pose(_outgoing, _source, Quaternion.identity, Quaternion.identity, 1f, 1f);
        Pose(_incoming, _destination, Quaternion.identity, _to, 1f, 1f);
        _incoming.gameObject.SetActive(true);
    }

    #endregion

    #region Private Methods

    /// <summary>큐브 중심에서 반지름만큼 떨어진 면의 위치와 자세를 갱신합니다.</summary>
    /// <param name="root">면 루트입니다.</param>
    /// <param name="face">면 번호입니다.</param>
    /// <param name="turn">큐브 중심을 기준으로 한 회전입니다.</param>
    /// <param name="orientation">면 내부의 화면 방향입니다.</param>
    /// <param name="scale">일시적인 축소 비율입니다.</param>
    /// <param name="visibility">정면에서 보이는 면의 폭 비율입니다.</param>
    private void Pose(Transform root, int face, Quaternion turn, Quaternion orientation,
        float scale, float visibility)
    {
        root.localPosition = Vector3.forward * _RADIUS + turn * (Vector3.back * (_RADIUS * scale));
        root.localScale = Vector3.one * scale;
        root.localRotation = turn * orientation;
        var poseLight = _enableFaceShading ? Mathf.Lerp(_minimumBrightness, 1f, visibility) : 1f;
        var alpha = visibility >= 1f ? 1f : Mathf.Clamp01(_objectFade.Evaluate(Mathf.Clamp01(visibility)));
        var first = face * StageData.FaceSize * StageData.FaceSize;
        for (var i = first; i < first + StageData.FaceSize * StageData.FaceSize; i++)
        {
            var (tile, color) = _tiles[i];
            tile.color = color * new Color(poseLight, poseLight, poseLight, 1f);
            SetObject(i, alpha);
        }
    }

    /// <summary>벽과 상자는 타일 위치를 따라가면서 정면을 유지하고 옆면에서 사라집니다.</summary>
    /// <param name="index">오브젝트가 있는 칸입니다.</param>
    /// <param name="alpha">원본 투명도에 곱할 값입니다.</param>
    private void SetObject(int index, float alpha)
    {
        var (sprite, color) = _objects[index];
        if (!sprite) return;
        if (_keepObjectsUpright) sprite.transform.rotation = Quaternion.identity;
        else sprite.transform.localRotation = Quaternion.identity;
        color.a *= alpha;
        sprite.color = color;
    }

    #endregion
}
