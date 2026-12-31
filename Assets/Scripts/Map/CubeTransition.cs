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
    [Tooltip("켜면 오브젝트가 면의 기울기를 따라가고 회전이 끝나면 화면 위쪽을 향합니다.")]
    [SerializeField] private bool _keepObjectsUpright = true;
    // 면의 노출 정도를 오브젝트 알파로 변환합니다.
    [Tooltip("X는 면의 가시성, Y는 불투명도 비율입니다.")]
    [SerializeField] private AnimationCurve _objectFade = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 한 걸음 중 두 면이 회전하는 동안 걸을 구간과 중앙 피벗의 접지 기준입니다.
    [Header("캐릭터 모서리 이동")]
    [Tooltip("한 칸 중 회전하면서 걷는 거리입니다. 양쪽 면에 절반씩 배분합니다.")]
    [SerializeField, Range(0f, 1f)] private float _edgeWalkDistance = 0.4f;
    [Tooltip("플레이어 중심에서 발밑까지의 거리입니다. 원본 스프라이트 로컬 단위입니다.")]
    [SerializeField, Min(0f)] private float _playerFootOffset = 0.40f;
    [Tooltip("NPC 중심에서 발밑까지의 거리입니다. 원본 스프라이트 로컬 단위입니다.")]
    [SerializeField, Min(0f)] private float _npcFootOffset = 0.35f;

    // 한 칸 밀기의 후반부에 모서리 뒤로 넘어가는 물체의 외형을 조절합니다.
    [Header("원소 및 장애물 모서리 이동")]
    [Tooltip("물체만 면을 넘어갈 때도 경계에서 폭과 불투명도를 줄입니다.")]
    [SerializeField] private bool _enableEdgePush = true;
    [Tooltip("한 칸 이동 중 모서리 연출을 시작할 비율입니다. 0.5는 타일 경계입니다.")]
    [SerializeField, Range(0f, 0.95f)] private float _edgePushStart = 0.5f;
    [Tooltip("경계 통과 진행률에 따른 이동 방향의 크기 비율입니다. 1에서 0으로 설정하세요.")]
    [SerializeField] private AnimationCurve _edgeScaleCurve = new(
        new Keyframe(0f, 1f, 0f, 0f), new Keyframe(1f, 0f, -Mathf.PI / 2f, 0f));
    [Tooltip("경계 통과 진행률에 따른 불투명도 비율입니다. 1에서 0으로 설정하세요.")]
    [SerializeField] private AnimationCurve _edgeFadeCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
    [Tooltip("모서리를 넘어갈 때 원래 색상에 곱할 최소 밝기입니다.")]
    [SerializeField, Range(0f, 1f)] private float _edgeMinimumBrightness = 0.65f;
    // 도착 면의 투명도와 물체 자체의 경계 연출이 겹칠 때 사용합니다.
    private float _incomingAlpha = 1f;
    // 전환 중인 한 캐릭터의 크기와 화면 기준 발 위치를 원본에서 한 번만 계산합니다.
    private Transform _walker;
    private Vector3 _originalScale;
    private Vector3 _footOffset;
    private Vector3 _direction;

    // 면 음영을 계산할 때 기준으로 삼는 타일과 원래 색상입니다.
    private readonly (SpriteRenderer Sprite, Color Color)[] _tiles = new (SpriteRenderer, Color)[StageData.CellCount];
    // 전환 중 투명도를 변경할 렌더러와 기준 색상입니다.
    private readonly (SpriteRenderer Sprite, Color Color)[] _objects = new (SpriteRenderer, Color)[StageData.CellCount];
    // 전환 중 투명도와 정립 방향을 함께 갱신할 목표 지점 렌더러와 기준 색상입니다.
    private readonly (SpriteRenderer Sprite, Color Color)[] _goals = new (SpriteRenderer, Color)[StageData.CellCount];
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

    /// <summary>회전 직전과 직후에 각각 걸을 거리입니다.</summary>
    public float ApproachDistance => (1f - _edgeWalkDistance) * 0.5f;

    /// <summary>회전 중 캐릭터와 밀린 물체가 공유하는 한 칸 이동 진행률입니다.</summary>
    public float WalkProgress { get; private set; }

    /// <summary>회전 중 현재 적용 중인 큐브 축소 배율입니다. 회전 구간 밖에서는 1입니다.</summary>
    public float CurrentScale { get; private set; } = 1f;

    #endregion

    #region Public Methods

    /// <summary>재배치 전에 회전 중인 면과 바닥 색상을 복원하고 이전 참조를 비웁니다.</summary>
    public void ResetStage()
    {
        RestoreWalker();
        CurrentScale = 1f;
        _incoming = null;
        _incomingAlpha = 1f;
        _outgoing = null;
        for (var i = 0; i < _tiles.Length; i++)
        {
            var (tile, color) = _tiles[i];
            if (tile) tile.color = color;
            _objects[i] = default;
            _goals[i] = default;
        }
    }

    /// <summary>스테이지 생성 시 각 칸의 렌더러와 원본 색상을 저장합니다.</summary>
    /// <param name="index">전체 칸 번호입니다.</param>
    /// <param name="tile">바닥 렌더러입니다.</param>
    /// <param name="item">배치한 오브젝트의 렌더러입니다. 빈칸이면 null입니다.</param>
    /// <param name="goal">배치한 목표 지점의 렌더러입니다. 목표 칸이 아니면 null입니다.</param>
    public void Register(int index, SpriteRenderer tile, SpriteRenderer item, SpriteRenderer goal = null)
    {
        _tiles[index] = (tile, tile.color);
        _objects[index] = item ? (item, item.color) : default;
        _goals[index] = goal ? (goal, goal.color) : default;
    }

    /// <summary>목표 지점의 겹침 또는 강조 색상이 바뀐 뒤 면 전환 기준 색상을 갱신합니다.</summary>
    /// <param name="index">전체 칸 번호입니다.</param>
    /// <param name="goal">배치한 목표 지점의 렌더러입니다. 없으면 null입니다.</param>
    public void RegisterGoal(int index, SpriteRenderer goal)
    {
        _goals[index] = goal ? (goal, goal.color) : default;
    }

    /// <summary>배치한 오브젝트의 렌더러를 새 칸으로 옮기고 정면 방향을 맞춥니다.</summary>
    /// <param name="source">출발 칸입니다.</param>
    /// <param name="target">도착 칸입니다.</param>
    public void MoveObject(int source, int target)
    {
        _objects[target] = _objects[source];
        _objects[source] = default;
        SetRenderer(_objects[target], 1f, Quaternion.identity);
    }

    /// <summary>화면 방향에 수직인 회전축과 양쪽 면의 기준 자세를 저장합니다.</summary>
    /// <param name="plan">모서리를 지나는 이동입니다.</param>
    /// <param name="faces">면 번호 순서의 루트입니다.</param>
    /// <param name="orientation">도착 면을 정면에서 본 회전 상태입니다.</param>
    /// <param name="direction">화면 기준 이동 방향입니다.</param>
    /// <param name="walker">출발 타일에 있는 캐릭터입니다.</param>
    /// <param name="isNpc">NPC의 발 위치 보정값을 사용할지 지정합니다.</param>
    /// <param name="startGround">부유 오프셋을 제외한 논리 바닥 출발 좌표입니다. 생략하면 walker의 현재 위치를 사용합니다.</param>
    public void Prepare(CubeMovePlan plan, Transform[] faces, CubeOrientation orientation,
        Vector3 direction, Transform walker, bool isNpc, Vector3? startGround = null)
    {
        _walker = walker;
        _originalScale = walker.localScale;
        _footOffset = walker.TransformVector(Vector3.down * (isNpc ? _npcFootOffset : _playerFootOffset));
        _edge = transform.InverseTransformPoint(startGround ?? walker.position) + direction * 0.5f;
        PrepareFaces(CubeBoard.FaceOf(plan.Start), CubeBoard.FaceOf(plan.Target), faces, orientation, direction);
    }

    /// <summary>이동과 관찰에 공통으로 사용할 두 면과 회전축을 설정합니다.</summary>
    /// <param name="source">현재 화면의 면입니다.</param>
    /// <param name="destination">다음에 표시할 인접 면입니다.</param>
    /// <param name="faces">면 번호 순으로 배치한 루트입니다.</param>
    /// <param name="orientation">도착 면의 화면 방향입니다.</param>
    /// <param name="direction">화면 기준 단위 방향입니다.</param>
    internal void PrepareFaces(FaceType source, FaceType destination, Transform[] faces,
        CubeOrientation orientation, Vector3 direction)
    {
        _direction = direction;
        _source = (int)source;
        _destination = (int)destination;
        _outgoing = faces[_source];
        _incoming = faces[_destination];
        _axis = Vector3.Cross(Vector3.forward, direction);
        _from = _outgoing.localRotation;
        _to = Quaternion.AngleAxis(-90f * orientation.QuarterTurns, Vector3.forward);
    }

    /// <summary>두 면과 함께 캐릭터를 축소하고 발 위치를 유지하며 모서리를 걷습니다.</summary>
    /// <param name="progress">회전 구간의 정규화 시간입니다.</param>
    /// <returns>발의 높이를 보정한 캐릭터 중앙 피벗의 월드 위치입니다.</returns>
    public Vector3 Rotate(float progress)
    {
        var (t, turn, next, scale) = RotateFaces(progress);
        var center = Vector3.forward * _RADIUS;
        // 모서리까지는 출발 면, 통과 후에는 도착 면의 접선 방향으로 걷습니다.
        var distance = (t - 0.5f) * _edgeWalkDistance;
        WalkProgress = 0.5f + distance;
        var tangent = (distance < 0f ? turn : next) * _direction;
        var surface = center + (turn * (_edge - center) + tangent * distance) * scale;
        _walker.localScale = _originalScale * scale;
        return transform.TransformPoint(surface) + _footOffset * (1f - scale);
    }

    /// <summary>캐릭터의 위치를 변경하지 않고 인접한 두 면을 회전합니다.</summary>
    /// <param name="progress">0에서 1 사이의 진행 시간입니다.</param>
    /// <returns>보행 연출에 사용할 보간값, 회전과 배율입니다.</returns>
    internal (float, Quaternion, Quaternion, float) RotateFaces(float progress)
    {
        var t = Mathf.Clamp01(_rotationCurve.Evaluate(progress));
        var angle = t * 90f;
        var scale = Mathf.Lerp(1f, _transitionScale, Mathf.Sin(t * Mathf.PI));
        CurrentScale = scale;
        var turn = Quaternion.AngleAxis(angle, _axis);
        var next = Quaternion.AngleAxis(angle - 90f, _axis);
        Pose(_outgoing, _source, turn, _from, scale, Mathf.Cos(angle * Mathf.Deg2Rad));
        // 비활성 면의 오브젝트가 Pose()의 초기 투명화 전에 원본 색상으로 Awake되도록 먼저 활성화합니다.
        if (!_incoming.gameObject.activeSelf) _incoming.gameObject.SetActive(true);
        Pose(_incoming, _destination, next, _to, scale, Mathf.Sin(angle * Mathf.Deg2Rad));

        return (t, turn, next, scale);
    }

    /// <summary>모서리를 넘는 물체를 이동축으로 접고, 중심이 가장자리를 따라가도록 이동 거리를 반환합니다.</summary>
    internal float FoldPush(int index, float progress, Vector3 originalScale, Vector3 screenStep, Vector3 localStep)
    {
        var (sprite, color) = _objects[index];
        if (!_enableEdgePush || !sprite) return progress;
        float t = Mathf.InverseLerp(_edgePushStart, 1f, progress);
        float width = Mathf.Clamp01(_edgeScaleCurve.Evaluate(t));
        var axis = _keepObjectsUpright ? screenStep : localStep;
        if (axis.x != 0f) originalScale.x *= width;
        else originalScale.y *= width;
        sprite.transform.localScale = originalScale;

        float light = Mathf.Lerp(_edgeMinimumBrightness, 1f, width);
        float alpha = Mathf.Clamp01(_edgeFadeCurve.Evaluate(t));
        if (sprite.transform.parent == _incoming) alpha *= _incomingAlpha;
        sprite.color = color * new Color(light, light, light, alpha);
        return Mathf.Lerp(progress, 0.5f, 1f - width);
    }

    /// <summary>회전한 면을 정면에 고정하고 이전 면의 임시 변환과 명암을 복원합니다.</summary>
    public void Complete()
    {
        RestoreWalker();
        CurrentScale = 1f;
        _outgoing.gameObject.SetActive(false);
        FlattenFaces();
        _incoming.gameObject.SetActive(true);
    }

    /// <summary>면 회전 도중 관찰할 때 이동자와 회전축을 보존한 채 두 면의 자세와 명암만 정리합니다.</summary>
    internal void FlattenFaces()
    {
        CurrentScale = 1f;
        Pose(_outgoing, _source, Quaternion.identity, Quaternion.identity, 1f, 1f);
        Pose(_incoming, _destination, Quaternion.identity, _to, 1f, 1f);
    }

    #endregion

    #region Private Methods

    /// <summary>정상 도착과 회전 도중 재배치 모두에서 원래 크기를 복원합니다.</summary>
    private void RestoreWalker()
    {
        if (_walker) _walker.localScale = _originalScale;
        _walker = null;
    }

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
        if (root == _incoming) _incomingAlpha = alpha;
        var first = face * StageData.FaceSize * StageData.FaceSize;
        for (var i = first; i < first + StageData.FaceSize * StageData.FaceSize; i++)
        {
            var (tile, color) = _tiles[i];
            tile.color = color * new Color(poseLight, poseLight, poseLight, 1f);
            SetRenderer(_objects[i], alpha, turn);
            SetRenderer(_goals[i], alpha, turn);
        }
    }

    /// <summary>면의 기울기와 가시성을 반영하고 설정에 따라 면 내부의 회전을 보정합니다.</summary>
    /// <param name="entry">대상 렌더러와 기준 색상입니다.</param>
    /// <param name="alpha">원본 투명도에 곱할 값입니다.</param>
    /// <param name="turn">면 내부의 방향을 제외한 큐브의 회전입니다.</param>
    private void SetRenderer((SpriteRenderer Sprite, Color Color) entry, float alpha, Quaternion turn)
    {
        var (sprite, color) = entry;
        if (!sprite) return;
        if (_keepObjectsUpright) sprite.transform.rotation = turn;
        else sprite.transform.localRotation = Quaternion.identity;
        color.a *= alpha;
        sprite.color = color;
    }

    #endregion
}
