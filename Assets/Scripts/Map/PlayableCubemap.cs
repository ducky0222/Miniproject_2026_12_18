using UnityEngine;

/// <summary>스테이지를 생성하고 화면 입력에 따라 면 전환과 점유 상태를 동기화합니다.</summary>
[RequireComponent(typeof(CubeTransition))]
public sealed class PlayableCubeMap : MonoBehaviour
{
    #region Constants and Fields

    [SerializeField] private StageData _stage;
    [SerializeField] private Movement2D _player;
    [SerializeField] private Pushable2D _boxTemplate;
    [SerializeField] private Transform _wallTemplate;
    [SerializeField] private Sprite _tileSprite;
    [SerializeField] private Material _tileMaterial;

    private readonly Transform[] _faces = new Transform[6];
    private readonly Pushable2D[] _boxes = new Pushable2D[StageData.CellCount];
    private CubeBoard _board;
    private CubeTransition _transition;
    private CubeOrientation _orientation;
    private CubeOrientation _nextOrientation;
    private CubeMovePlan _plan;
    private Vector3 _start;
    private Vector3 _offset;
    private float _halfStep;
    private float _rotationTime;
    private bool _entered;

    #endregion

    #region Public Properties

    public FaceType CurrentFace { get; private set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>스테이지 초기 배치를 복사하고 시작 면만 활성화합니다.</summary>
    private void Awake()
    {
        if (_stage == null || _player == null || _boxTemplate == null
            || _wallTemplate == null || _tileSprite == null || _tileMaterial == null)
        {
            Debug.LogError("PlayableCubeMap의 Scene 참조를 확인하세요.", this);
            return;
        }

        _transition = GetComponent<CubeTransition>();
        _player.GetComponent<SpriteRenderer>().sortingOrder = 2;
        var cells = new MapObjectType[StageData.CellCount];
        var playerCount = 0;
        var start = 0;
        for (var i = 0; i < StageData.CellCount; i++)
        {
            cells[i] = _stage.GetOccupant(CubeBoard.FaceOf(i), i % StageData.FaceSize, 
                i / StageData.FaceSize % StageData.FaceSize);
            if (cells[i] != MapObjectType.Player) continue;
            playerCount++;
            start = i;
        }

        if (playerCount != 1)
        {
            Debug.LogError("스테이지에 플레이어 한 명을 배치하세요.", _stage);
            return;
        }

        _board = new CubeBoard(cells, start);
        for (var i = 0; i < _faces.Length; i++)
        {
            var root = new GameObject(((FaceType)i).ToString());
            root.transform.SetParent(transform, false);
            root.SetActive(false);
            _faces[i] = root.transform;
        }

        for (var i = 0; i < StageData.CellCount; i++) CreateCell(i, cells[i]);
        CurrentFace = CubeBoard.FaceOf(start);
        _faces[(int)CurrentFace].gameObject.SetActive(true);
        _player.transform.position = transform.TransformPoint(LocalPosition(start));
    }

    #endregion

    #region Public Methods

    /// <summary>화면 입력을 논리 방향으로 변환하고 한 칸 이동의 전체 시간을 계산합니다.</summary>
    /// <param name="input">화면 기준 이동 입력입니다.</param>
    /// <param name="speed">초당 이동할 칸 수입니다.</param>
    /// <param name="duration">모서리 회전을 포함한 이동 시간입니다.</param>
    public bool TryBeginStep(Vector2 input, float speed, out float duration)
    {
        duration = 0f;
        if (_board == null || input == Vector2.zero || speed <= 0f) return false;
        var screen = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
            ? input.x > 0 ? CubeEdge.East : CubeEdge.West
            : input.y > 0 ? CubeEdge.North : CubeEdge.South;
        if (!_board.TryPlanStep(_orientation.ToLocalDirection(screen), out _plan)) return false;

        _offset = screen switch
        {
            CubeEdge.North => Vector3.up,
            CubeEdge.East => Vector3.right,
            CubeEdge.South => Vector3.down,
            _ => Vector3.left
        };
        _halfStep = Mathf.Max(0.0005f, 0.5f / speed);
        _rotationTime = _plan.ChangesFace ? _transition.Duration : 0f;
        duration = 2f * _halfStep + _rotationTime;
        _start = _player.transform.position;
        _entered = false;
        if (_plan.ChangesFace)
        {
            _nextOrientation = CubeOrientation.Align(screen, _plan.Arrival);
            _transition.Prepare(_plan, _faces, _nextOrientation, _offset, 
                transform.InverseTransformPoint(_start));
        }
        else if (_plan.BoxTarget >= 0) _boxes[_plan.Target].BeginPush(_offset);
        return true;
    }

    /// <summary>일반 이동 또는 모서리 접근, 회전, 도착 이동을 시간 순서대로 표시합니다.</summary>
    /// <param name="elapsed">이번 이동의 누적 시간입니다.</param>
    /// <param name="curve">걷기와 상자 밀기에 사용할 보간 곡선입니다.</param>
    public void AnimateStep(float elapsed, AnimationCurve curve)
    {
        if (!_plan.ChangesFace)
        {
            var progress = Mathf.Clamp01(curve.Evaluate(elapsed / (2f * _halfStep)));
            _player.transform.position = _start + _offset * progress;
            if (_plan.BoxTarget >= 0) _boxes[_plan.Target].SetProgress(progress);
            return;
        }

        if (elapsed < _halfStep)
        {
            _player.transform.position = _start + _offset * (0.5f * curve.Evaluate(elapsed / _halfStep));
            return;
        }

        var afterRotation = elapsed - _halfStep - _rotationTime;
        if (afterRotation < 0f)
        {
            _player.transform.position = _transition.Rotate((elapsed - _halfStep) / _rotationTime);
            return;
        }

        EnterFace();
        var entry = Mathf.Clamp01(curve.Evaluate(afterRotation / _halfStep));
        _player.transform.position = TargetPosition() - _offset * (0.5f * (1f - entry));
        if (_plan.BoxTarget >= 0) _boxes[_plan.Target].SetProgress(entry);
    }

    /// <summary>프레임이 건너뛴 경우에도 최종 자세를 맞춘 후 이동을 한 번 확정합니다.</summary>
    public void FinishStep()
    {
        if (_plan.ChangesFace) EnterFace();
        if (_plan.BoxTarget >= 0)
        {
            var box = _boxes[_plan.Target];
            _boxes[_plan.Target] = null;
            _boxes[_plan.BoxTarget] = box;
            Place(box.transform, _plan.BoxTarget);
            _transition.MoveBox(_plan.Target, _plan.BoxTarget);
        }
        _player.transform.position = TargetPosition();
        _board.CommitStep(_plan);
    }

    #endregion

    #region Private Methods

    /// <summary>회전이 끝난 면을 고정하고 그 면의 상자가 움직일 준비를 합니다.</summary>
    private void EnterFace()
    {
        if (_entered) return;
        _entered = true;
        _transition.Complete();
        CurrentFace = CubeBoard.FaceOf(_plan.Target);
        _orientation = _nextOrientation;
        if (_plan.BoxTarget >= 0) _boxes[_plan.Target].BeginPush(_offset);
    }

    /// <summary>현재 표시 회전을 반영한 플레이어의 도착 지점을 구합니다.</summary>
    private Vector3 TargetPosition() => _faces[(int)CurrentFace].TransformPoint(LocalPosition(_plan.Target));

    /// <summary>바닥과 해당 칸의 벽 또는 상자를 생성합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    /// <param name="occupant">초기 점유 종류입니다.</param>
    private void CreateCell(int index, MapObjectType occupant)
    {
        var tile = new GameObject("Floor").AddComponent<SpriteRenderer>();
        tile.sprite = _tileSprite;
        tile.sharedMaterial = _tileMaterial;
        tile.sortingOrder = -1;
        // TODO 현재 테스트 맵의 색깔로 체스판처럼 약간의 명암이 들어가있음. 리소스가 많이 들어오면 색깔은 하얀색을 할것.
        tile.color = index % 2 == 0 ? new Color(0.19f, 0.24f, 0.31f) : new Color(0.22f, 0.28f, 0.36f);
        tile.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
        Place(tile.transform, index);

        SpriteRenderer item = null;
        switch (occupant)
        {
            case MapObjectType.Wall:
            {
                var wall = Instantiate(_wallTemplate);
                wall.name = "Wall";
                wall.localScale = new Vector3(0.96f, 0.96f, 1f);
                Place(wall, index);
                item = wall.GetComponent<SpriteRenderer>();
                break;
            }
            case MapObjectType.Pushable:
                _boxes[index] = Instantiate(_boxTemplate);
                _boxes[index].name = "Box";
                Place(_boxes[index].transform, index);
                item = _boxes[index].GetComponent<SpriteRenderer>();
                break;
        }
        _transition.Register(index, tile, item);
    }

    /// <summary>지정한 칸의 면 아래에 오브젝트를 배치합니다.</summary>
    /// <param name="item">배치할 오브젝트입니다.</param>
    /// <param name="index">도착 칸입니다.</param>
    private void Place(Transform item, int index)
    {
        item.SetParent(_faces[(int)CubeBoard.FaceOf(index)], false);
        item.localPosition = LocalPosition(index);
        item.gameObject.SetActive(true);
    }

    /// <summary>면 중앙을 원점으로 하는 로컬 위치를 계산합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    private static Vector3 LocalPosition(int index)
    {
        const int center = StageData.FaceSize / 2;
        // ReSharper disable once PossibleLossOfFraction
        return new Vector3(index % StageData.FaceSize - center, index / StageData.FaceSize % StageData.FaceSize - center, 0f);
    }

    #endregion
}
