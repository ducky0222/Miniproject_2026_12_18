using UnityEngine;

/// <summary>스테이지를 생성하고 화면 입력에 따라 면 전환과 점유 상태를 동기화합니다.</summary>
[RequireComponent(typeof(CubeTransition))]
public sealed partial class PlayableCubemap : MonoBehaviour
{
    #region Constants and Fields

    // 재시작 시 복원할 원본 배치입니다.
    [Tooltip("처음 배치할 StageData를 지정하세요.")]
    [SerializeField] private StageData _stage;
    // 걸음 진행과 위치를 맵에 맞춰 동기화합니다.
    [Tooltip("플레이어의 Movement2D를 연결하세요.")]
    [SerializeField] private Movement2D _player;
    // 칸에 배치할 오브젝트의 생성과 반환을 관리합니다.
    [Tooltip("스테이지 카탈로그에 맞는 MapObjectPool을 연결하세요.")]
    [SerializeField] private MapObjectPool _objectPool;
    // 바닥 칸을 그릴 공통 이미지입니다.
    [Tooltip("각 칸의 바닥에 사용할 스프라이트를 지정하세요.")]
    [SerializeField] private Sprite _tileSprite;
    // 타일 렌더러가 공유하는 재질입니다.
    [Tooltip("바닥 스프라이트에 적용할 재질을 지정하세요.")]
    [SerializeField] private Material _tileMaterial;

    // 면 번호로 활성화와 회전을 제어할 부모를 찾습니다.
    private readonly Transform[] _faces = new Transform[6];
    // 칸별로 배치된 인스턴스를 추적해 이동하거나 반환합니다.
    private readonly MapObject[] _objects = new MapObject[StageData.CellCount];
    // 칸별 바닥 렌더러를 전환 연출에 등록합니다.
    private readonly SpriteRenderer[] _tiles = new SpriteRenderer[StageData.CellCount];
    // 스테이지를 읽어 일반 보드에 전달할 점유 배열입니다.
    private readonly MapObjectType[] _cells = new MapObjectType[StageData.CellCount];
    // 일반 밀기 연출에서 상자의 출발 위치입니다.
    private Vector3 _itemStart;
    // 일반 스테이지의 이동 판정과 점유 상태를 관리합니다.
    private CubeBoard _board;
    // 두 면 사이의 회전과 음영 처리를 담당합니다.
    private CubeTransition _transition;
    // 화면 입력을 현재 면의 방향으로 변환할 기준입니다.
    private CubeOrientation _orientation;
    // 면 진입 후 사용할 회전 상태입니다.
    private CubeOrientation _nextOrientation;
    // 현재 걸음이 끝날 때 반영할 이동 경로입니다.
    private CubeMovePlan _plan;
    // 이번 걸음의 플레이어 출발 위치입니다.
    private Vector3 _start;
    // 화면 기준 한 칸의 이동 벡터입니다.
    private Vector3 _offset;
    // 모서리까지 또는 모서리부터 반 칸을 걷는 시간(초)입니다.
    private float _halfStep;
    // 걸음에 포함된 회전 시간이며 같은 면 안에서는 0초입니다.
    private float _rotationTime;
    // 한 걸음에서 도착 면 진입 처리를 한 번만 실행하도록 표시합니다.
    private bool _entered;

    #endregion

    #region Public Properties

    /// <summary>현재 플레이어를 표시하는 큐브 면입니다.</summary>
    public FaceType CurrentFace { get; private set; }
    /// <summary>애니메이션에 전달할 화면 기준 진행 방향입니다.</summary>
    internal CubeEdge ScreenDirection { get; private set; }
    /// <summary>일반 상자 또는 상호작용 물체를 밀 예정이면 true입니다.</summary>
    internal bool IsPushStep => _plan.BoxTarget >= 0 || _pending?.Pushed.Count > 0;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>스테이지 초기 배치를 복사하고 시작 면만 활성화합니다.</summary>
    private void Awake()
    {
        if (!_player || !_objectPool || !_objectPool.Catalog || !_tileSprite || !_tileMaterial)
        {
            Debug.LogError("PlayableCubemap의 Scene 참조를 확인하세요.", this);
            return;
        }

        _transition = GetComponent<CubeTransition>();
        _player.GetComponent<SpriteRenderer>().sortingOrder = 2;
        for (var i = 0; i < _faces.Length; i++)
        {
            var root = new GameObject(((FaceType)i).ToString());
            root.transform.SetParent(transform, false);
            root.SetActive(false);
            _faces[i] = root.transform;
        }

        for (int i = 0; i < _tiles.Length; i++) CreateFloor(i);
        if (gameObject.scene.path == "Assets/Scenes/TestScene_JW.unity")
            ShowExample(0);
        else LoadStage(_stage);
    }

    #endregion

    #region Public Methods

    /// <summary>현재 스테이지의 원본 배치를 복원합니다.</summary>
    [ContextMenu("스테이지 다시 배치")]
    public void RestartStage()
    {
        if (_testMode == TestMode.InteractionExample) ShowExample(_example);
        else if (_testMode == TestMode.NpcExample) ShowNpcExample(_npcExample);
        else LoadStage(_stage);
    }

    /// <summary>배치를 검증한 뒤 테스트 씬에서는 커스텀 상호작용 모드로, 일반 씬에서는 기본 보드로 엽니다.</summary>
    /// <param name="stage">표시할 스테이지의 원본 데이터입니다.</param>
    /// <returns>검증 후 배치를 완료하면 true이고 잘못된 배치이면 false입니다.</returns>
    public bool LoadStage(StageData stage)
    {
        if (!Application.isPlaying || !_transition) return false;
        if (!stage || !stage.HasValidSize)
        {
            Debug.LogError("150칸으로 구성된 StageData가 필요합니다.", this);
            return false;
        }
        var catalog = _objectPool.Catalog;
        if (!catalog.Validate(out var error))
        {
            Debug.LogError(error, catalog);
            return false;
        }

        int start = -1;
        for (int i = 0; i < StageData.CellCount; i++)
        {
            var cell = stage.GetCell(i);
            if (cell.Occupant == MapObjectType.None) continue;
            if (!catalog.Find(cell.Occupant, cell.Subtype))
            {
                Debug.LogError($"{i}번 칸의 정의를 찾을 수 없습니다.", stage);
                return false;
            }
            if (cell.Occupant != MapObjectType.Player) continue;
            if (start >= 0)
            {
                Debug.LogError("플레이어가 여러 명입니다.", stage);
                return false;
            }
            start = i;
        }

        if (start < 0)
        {
            Debug.LogError("플레이어를 한 명 배치하세요.", stage);
            return false;
        }

        if (_testMode != TestMode.None)
        {
            var state = InteractionBoardFactory.Create(stage, start, out int holes);
            if (holes != 0 && holes != 2)
                Debug.LogWarning($"{stage.name}의 구멍이 {holes}개입니다. 정확히 2개일 때만 연결됩니다.", stage);
            _stage = stage;
            ShowBoard(TestMode.CustomStage, state);
            return true;
        }
        ResetPlacement();

        for (int i = 0; i < _objects.Length; i++)
        {
            if (!_objects[i]) continue;
            var cell = stage.GetCell(i);
            var previous = _objects[i].Definition;
            if (previous.IsPooled && previous == catalog.Find(cell.Occupant, cell.Subtype))
            {
                _objects[i].ResetAppearance();
                var item = _objects[i].transform;
                item.SetLocalPositionAndRotation(LocalPosition(i), previous.Prefab.transform.localRotation);
                item.localScale = previous.Prefab.transform.localScale;
                continue;
            }
            _objectPool.Release(_objects[i]);
            _objects[i] = null;
        }

        _stage = stage;
        for (int i = 0; i < _cells.Length; i++)
        {
            var cell = stage.GetCell(i);
            _cells[i] = cell.Occupant;
            if (!_objects[i] && cell.Occupant != MapObjectType.None && cell.Occupant != MapObjectType.Player)
            {
                var definition = catalog.Find(cell.Occupant, cell.Subtype);
                _objects[i] = _objectPool.Get(definition, _faces[(int)CubeBoard.FaceOf(i)], LocalPosition(i));
            }
            _transition.Register(i, _tiles[i], _objects[i] ? _objects[i].Renderer : null);
        }
        if (_board == null) _board = new CubeBoard(_cells, start);
        else _board.ResetPlayer(start);
        CurrentFace = CubeBoard.FaceOf(start);
        _faces[(int)CurrentFace].gameObject.SetActive(true);
        _player.transform.position = transform.TransformPoint(LocalPosition(start));
        return true;
    }

    /// <summary>화면 입력을 논리 방향으로 변환하고 한 칸 이동의 전체 시간을 계산합니다.</summary>
    /// <param name="input">화면 기준 이동 입력입니다.</param>
    /// <param name="speed">초당 이동할 칸 수입니다.</param>
    /// <param name="duration">모서리 회전을 포함한 이동 시간입니다.</param>
    /// <returns>이동 계획을 세웠으면 true입니다. 이때만 duration을 사용합니다.</returns>
    public bool TryBeginStep(Vector2 input, float speed, out float duration)
    {
        duration = 0f;
        if (_run != null) return false;
        if ((_board == null && _interaction == null) || input == Vector2.zero || speed <= 0f) return false;
        var screen = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
            ? input.x > 0 ? CubeEdge.East : CubeEdge.West
            : input.y > 0 ? CubeEdge.North : CubeEdge.South;
        ScreenDirection = screen;
        var direction = _orientation.ToLocalDirection(screen);
        if (_interaction != null)
        {
            if (_pending != null) return false;
            _pending = _interaction.Plan(direction, out _plan);
            if (_pending == null) return false;
        }
        else if (!_board.TryPlanStep(direction, out _plan)) return false;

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
        else if (_plan.BoxTarget >= 0) _itemStart = _objects[_plan.Target].transform.position;
        return true;
    }

    /// <summary>일반 이동 또는 모서리 접근, 회전, 도착 이동을 시간 순서대로 표시합니다.</summary>
    /// <param name="elapsed">이번 이동의 누적 시간입니다.</param>
    /// <param name="curve">걷기와 아이템 밀기에 사용할 보간 곡선입니다.</param>
    public void AnimateStep(float elapsed, AnimationCurve curve)
    {
        if (!_plan.ChangesFace)
        {
            var progress = Mathf.Clamp01(curve.Evaluate(elapsed / (2f * _halfStep)));
            _player.transform.position = _start + _offset * progress;
            AnimatePush(progress);
            if (_plan.BoxTarget >= 0) _objects[_plan.Target].transform.position = _itemStart + _offset * progress;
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
        AnimatePush(entry);
        if (_plan.BoxTarget >= 0) _objects[_plan.Target].transform.position = _itemStart + _offset * entry;
    }

    /// <summary>프레임이 건너뛴 경우에도 최종 자세를 맞춘 후 이동을 한 번 확정합니다.</summary>
    public void FinishStep()
    {
        if (_plan.ChangesFace) EnterFace();
        if (_pending != null)
        {
            ApplyInteraction(_pending);
            _pending = null;
            return;
        }
        if (_plan.BoxTarget >= 0)
        {
            var item = _objects[_plan.Target];
            _objects[_plan.Target] = null;
            _objects[_plan.BoxTarget] = item;
            Place(item.transform, _plan.BoxTarget);
            _transition.MoveObject(_plan.Target, _plan.BoxTarget);
        }
        _player.transform.position = TargetPosition();
        _board.CommitStep(_plan);
    }

    #endregion

    #region Private Methods

    /// <summary>회전이 끝난 면을 고정하고 그 면의 아이템가 움직일 준비를 합니다.</summary>
    private void EnterFace()
    {
        if (_entered) return;
        _entered = true;
        _transition.Complete();
        CurrentFace = CubeBoard.FaceOf(_plan.Target);
        _orientation = _nextOrientation;
        if (_plan.BoxTarget >= 0) _itemStart = _objects[_plan.Target].transform.position;
    }

    /// <summary>현재 표시 회전을 반영한 플레이어의 도착 지점을 구합니다.</summary>
    /// <returns>현재 면의 변환을 적용한 플레이어의 목표 월드 위치입니다.</returns>
    private Vector3 TargetPosition() => _faces[(int)CurrentFace].TransformPoint(LocalPosition(_plan.Target));

    /// <summary>스테이지 교체 시 재사용할 바닥을 한 번 생성합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    private void CreateFloor(int index)
    {
        var tile = new GameObject("Floor").AddComponent<SpriteRenderer>();
        tile.sprite = _tileSprite;
        tile.sharedMaterial = _tileMaterial;
        tile.sortingOrder = -1;
        // TODO 현재 테스트 맵의 색깔로 체스판처럼 약간의 명암이 들어가있음. 리소스가 많이 들어오면 색깔은 하얀색을 할것.
        //tile.color = index % 2 == 0 ? new Color(0.19f, 0.24f, 0.31f) : new Color(0.22f, 0.28f, 0.36f);
        tile.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
        Place(tile.transform, index);

        _tiles[index] = tile;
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
    /// <returns>면 중심을 원점으로 하는 칸의 로컬 위치입니다.</returns>
    private static Vector3 LocalPosition(int index)
    {
        const int center = StageData.FaceSize / 2;
        // ReSharper disable once PossibleLossOfFraction
        return new Vector3(index % StageData.FaceSize - center, index / StageData.FaceSize % StageData.FaceSize - center, 0f);
    }

    #endregion
}
