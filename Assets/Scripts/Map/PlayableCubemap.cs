using UnityEngine;

/// <summary>스테이지를 생성하고 화면 입력에 따라 면 전환과 점유 상태를 동기화합니다.</summary>
[RequireComponent(typeof(CubeTransition))]
public sealed partial class PlayableCubemap : MonoBehaviour
{
    #region Constants and Fields

    // 초기화할 때만 읽고 실행 중에는 선택한 예제 모드로 입력을 구분합니다.
    [Header("테스트 설정")]
    [Tooltip("켜면 선택 요청을 사용하지 않고 테스트 UI와 숫자키 1·2·3을 사용합니다.")]
    [SerializeField] private bool _enableTestMode;

    // 예제 전환 키를 유지하면서 인게임 UI를 바로 시험할 때 사용합니다.
    [Tooltip("테스트 모드에서도 상호작용 예제 대신 지정한 스테이지를 먼저 표시합니다.")]
    [SerializeField] private bool _startWithStage;
    // 관찰 기능이 없는 기존 씬에서는 비어 있습니다.
    private CubePreviewController _preview;
    // 플레이어가 함정 위에 있을 때 부유 높이와 그림자 연동을 담당합니다.
    private PlayerTrapFeedback _trapFeedback;
    // 물웅덩이 위와 북쪽 물가에서 플레이어 수면 반사·파문·물방울을 담당합니다.
    private PlayerWaterReflection _waterReflection;

    [Header("스테이지 설정")]
    // 기존 테스트 씬은 진행 매니저가 있어도 선택 요청을 가져가지 않습니다.
    [Tooltip("정식 PlayScene에서만 켭니다. 테스트 모드가 꺼져 있을 때 선택한 맵을 불러옵니다.")]
    [SerializeField] private bool _useStageSelection;
    // 재시작 시 복원할 원본 배치입니다.
    [Tooltip("테스트 또는 에디터 직접 실행용 원본입니다. 정상 입장 시 선택한 원본으로 갱신됩니다.")]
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
    // 깃발이 원소, 장애물, 플레이어 또는 NPC와 겹칠 때 원본 알파에 곱할 비율입니다.
    [Tooltip("깃발이 다른 오브젝트나 캐릭터와 겹칠 때의 불투명도 비율입니다.")]
    [SerializeField, Range(0f, 1f)] private float _goalOverlapAlpha = 0.35f;

    // 면 번호로 활성화와 회전을 제어할 부모를 찾습니다.
    private readonly Transform[] _faces = new Transform[6];
    // 칸별로 배치된 점유 인스턴스를 추적해 이동하거나 반환합니다.
    private readonly MapObject[] _objects = new MapObject[StageData.CellCount];
    // 칸별 목표 지점(깃발) 인스턴스를 점유물과 분리해 상시 유지합니다.
    private readonly MapObject[] _goals = new MapObject[StageData.CellCount];
    // 칸별 바닥 렌더러를 전환 연출에 등록합니다.
    private readonly SpriteRenderer[] _tiles = new SpriteRenderer[StageData.CellCount];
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
    // 넉백이 포함된 걸음에서 밀기 완료 시점과 넉백 구간 시간(초)입니다.
    private float _knockbackDuration;
    private float _knockbackRotationTime;
    // 넉백 슬라이드의 출발 위치와 화면 기준 이동 벡터입니다.
    private Vector3 _knockbackStart;
    private Vector3 _knockbackOffset;
    // 넉백 시작 및 넉백 중 도착 면 진입을 한 번씩만 처리합니다.
    private bool _knockbackStarted;
    private bool _knockbackEntered;
    // 막힌 밀기 연출 중 같은 면 앞칸에서 미세하게 흔들리는 대상 칸 인덱스이며 없으면 -1입니다.
    private int _blockedTargetIndex = -1;
    // 넉백으로 면 경계를 넘은 뒤 적용할 화면 방향입니다.
    private CubeOrientation _knockbackNextOrientation;

    #endregion

    #region Public Properties

    /// <summary>현재 플레이어를 표시하는 큐브 면입니다.</summary>
    public FaceType CurrentFace { get; private set; }
    /// <summary>애니메이션에 전달할 화면 기준 진행 방향입니다.</summary>
    internal CubeEdge ScreenDirection { get; private set; }
    /// <summary>원소 또는 장애물를 밀 예정이면 true입니다.</summary>
    internal bool IsPushStep => _pending?.Pushed.Count > 0;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>맵을 그릴 준비를 마친 뒤 실행 경로에 맞는 최초 배치만 구성합니다.</summary>
    private void Awake()
    {
        if (!ValidateReferences()) return;
        InitializeComponents();
        InitializeFaces();
        InitializeTiles();
        InitializeStage();
    }

    /// <summary>NPC 진행은 입력 장치와 테스트 모드에 관계없이 갱신합니다.</summary>
    private void Update()
    {
        if (_dialogOpen && (_freezeDialog || _manager.CurrentState != GameState.NpcRunning)) return;
        if (!_dialogOpen && _testMode != TestMode.None) ReadTestInput();
        if (IsInteractionPlaying) _visualPlayer.Tick(this, Time.deltaTime);
        if (_run == null || Time.deltaTime <= 0f) return;
        if (_manager && _manager.CurrentState == GameState.Observing) Observe(Time.deltaTime);
        else TickNpc(Time.deltaTime);
    }

    #endregion

    #region Initialization

    /// <summary>초기 배치에 필요한 씬 연결을 검사합니다.</summary>
    /// <returns>맵을 구성할 수 있으면 true입니다.</returns>
    private bool ValidateReferences()
    {
        if (!_player || !_player.TryGetComponent<SpriteRenderer>(out _) ||
            !_objectPool || !_objectPool.Catalog || !_tileSprite || !_tileMaterial)
        {
            Debug.LogError("PlayableCubemap의 Scene 참조를 확인하세요.", this);
            return false;
        }
        return true;
    }

    /// <summary>면 전환과 플레이어 연출에 필요한 컴포넌트를 준비합니다.</summary>
    private void InitializeComponents()
    {
        _transition = GetComponent<CubeTransition>();
        _preview = GetComponent<CubePreviewController>();
        _player.GetComponent<SpriteRenderer>().sortingOrder = 2;
        if (!_player.TryGetComponent<ObjectShadow>(out _))
        {
            var shadow = _player.gameObject.AddComponent<ObjectShadow>();
            shadow.Configure(new Vector2(0f, -0.38f), new Vector2(0.54f, 0.22f), new Color(0f, 0f, 0f, 0.34f));
        }
        if (!_player.TryGetComponent(out _trapFeedback))
            _trapFeedback = _player.gameObject.AddComponent<PlayerTrapFeedback>();
        if (!_player.TryGetComponent(out _waterReflection))
            _waterReflection = _player.gameObject.AddComponent<PlayerWaterReflection>();
    }

    /// <summary>첫 배치에서 사용할 여섯 면의 부모를 생성합니다.</summary>
    private void InitializeFaces()
    {
        for (var i = 0; i < _faces.Length; i++)
        {
            var root = new GameObject(((FaceType)i).ToString());
            root.transform.SetParent(transform, false);
            root.SetActive(false);
            _faces[i] = root.transform;
        }
    }

    /// <summary>스테이지가 바뀌어도 재사용하는 바닥을 한 번만 생성합니다.</summary>
    private void InitializeTiles()
    {
        for (var i = 0; i < _tiles.Length; i++) CreateFloor(i);
    }

    /// <summary>테스트와 정식 입장을 구분해 기본 맵을 먼저 생성하는 일을 방지합니다.</summary>
    private void InitializeStage()
    {
        if (_enableTestMode)
        {
            if (!_startWithStage)
            {
                ShowExample(0);
                return;
            }
            _testMode = TestMode.CustomStage;
            if (!LoadStage(_stage, playNpcRestart: true)) ShowExample(0);
            return;
        }

        var progress = StageProgressManager.Instance;
        if (!_useStageSelection || (Application.isEditor && !progress))
        {
            LoadStage(_stage, playNpcRestart: true);
            return;
        }

        // 정식 입장이 거절되면 Inspector 원본으로 우회하거나 재시작할 수 없게 합니다.
        _stage = null;
        if (!progress || !progress.TryConsumeSelectedStage(out var selected))
        {
            Debug.LogError("유효한 스테이지 선택 요청이 없어 입장을 중단했습니다.", this);
            return;
        }

        bool confirmed = false;
        try
        {
            confirmed = LoadStage(selected, playNpcRestart: true) && progress.TryConfirmEntry(CurrentStage);
            if (confirmed)
            {
                // 직접 실행과 테스트 맵에는 진행 기록을 쓸 권한을 부여하지 않습니다.
                if (!TryGetComponent<PlaySceneController>(out var controller))
                    controller = gameObject.AddComponent<PlaySceneController>();
                controller.Bind(this, progress);
            }
            else Debug.LogError("선택한 스테이지의 초기 배치를 확정하지 못했습니다.", this);
        }
        finally
        {
            if (!confirmed) progress.LeaveStage();
        }
    }

    #endregion

    #region Public Methods

    /// <summary>현재 스테이지의 원본 배치를 복원합니다. 유저 직접 초기화이므로 NPC 등장 연출은 생략합니다.</summary>
    [ContextMenu("스테이지 다시 배치")]
    public void RestartStage()
    {
        if (!CanLoadBoard) return;
        if (_testMode == TestMode.InteractionExample) ShowExample(_example);
        else if (_testMode == TestMode.NpcExample) ShowNpcExample(_npcExample);
        else LoadStage(_stage, playNpcRestart: false);
    }

    /// <summary>배치를 검증한 뒤 모든 모드에서 동일한 상호작용 보드를 생성합니다.</summary>
    /// <param name="stage">표시할 스테이지의 원본 데이터입니다.</param>
    /// <returns>검증 후 배치를 완료하면 true이고 잘못된 배치이면 false입니다.</returns>
    public bool LoadStage(StageData stage) => LoadStage(stage, playNpcRestart: false);

    /// <summary>배치를 검증한 뒤 필요 시 NPC 등장 연출과 함께 상호작용 보드를 생성합니다.</summary>
    /// <param name="stage">표시할 스테이지의 원본 데이터입니다.</param>
    /// <param name="playNpcRestart">최초 입장처럼 NPC 등장 애니메이션을 재생할지 여부입니다.</param>
    /// <returns>검증 후 배치를 완료하면 true이고 잘못된 배치이면 false입니다.</returns>
    internal bool LoadStage(StageData stage, bool playNpcRestart)
    {
        if (!Application.isPlaying || !_transition || !CanLoadBoard) return false;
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

        var state = InteractionBoardFactory.Create(stage, start);
        for (int i = 0; i < state.Cells.Length; i++)
        {
            if (state.Cells[i] != InteractionPiece.Hole) continue;
            int other = CubeTopology.GetOppositeIndex(i);
            if (state.Cells[other] != InteractionPiece.Hole)
                Debug.LogWarning($"{stage.name}의 {CubeTopology.CellLabel(i)} 구멍은 반대편 " +
                    $"{CubeTopology.CellLabel(other)}에 구멍이 없어 연결되지 않습니다.", stage);
        }
        _stage = stage;
        if (_testMode != TestMode.None) _testMode = TestMode.CustomStage;
        ShowBoard(state, stage.NpcStartDirection, playNpcRestart: playNpcRestart);
        return true;
    }

    /// <summary>회전과 이동에 공통으로 사용할 주축을 정합니다.</summary>
    /// <param name="input">0이 아닌 화면 입력입니다.</param>
    /// <returns>두 축의 크기가 같으면 가로 방향을 우선합니다.</returns>
    internal static CubeEdge GetScreenDirection(Vector2 input) =>
        Mathf.Abs(input.x) >= Mathf.Abs(input.y)
            ? input.x > 0 ? CubeEdge.East : CubeEdge.West
            : input.y > 0 ? CubeEdge.North : CubeEdge.South;

    /// <summary>배치가 준비되고 진행 중인 이동, NPC 실행이나 NPC 등장 연출이 없을 때만 방향 입력을 받습니다.</summary>
    internal bool CanAcceptStep => PlacementActive && (!_preview || !_preview.IsPreviewing) && _run == null &&
        _interaction != null && _pending == null && !IsInteractionPlaying && !_player.IsTurning && !IsNpcRestarting;

    /// <summary>현재 진행 단계에서 상하좌우 수동 화면 전환을 시작할 수 있으면 참입니다.</summary>
    internal bool CanRotateView
    {
        get
        {
            if (_interaction == null || _dialogOpen || _pauseMenuOpen || _viewTransitioning || IsNpcRestarting) return false;
            if (_manager && (_manager.IsNotifying || !_manager.Can(GameAction.Rotate))) return false;
            if (_run == null) return _pending == null && !_player.IsTurning;
            return IsObserving || IsNpcRunning;
        }
    }

    /// <summary>회전 버튼 외형을 활성 색으로 유지할지 나타냅니다. 짧은 이동·회전·일시정지·팝업 중에도 깜빡이지 않습니다.</summary>
    internal bool CanDisplayRotateView
    {
        get
        {
            if (_interaction == null) return false;
            if (!_manager) return _run == null || IsObserving || IsNpcRunning;
            return _manager.CurrentState is GameState.Placement or GameState.PlacementPaused
                or GameState.NpcRunning or GameState.Observing;
        }
    }

    /// <summary>진행 중인 수동 화면 전환 타이머와 Space 복귀 입력을 처리할 수 있는 단계인지 나타냅니다.</summary>
    internal bool CanTickPreview => _interaction != null && !_dialogOpen && !_pauseMenuOpen &&
        (!_manager || (!_manager.IsNotifying && _manager.Can(GameAction.Rotate))) &&
        (_run == null || IsObserving || IsNpcRunning);

    /// <summary>관찰 중에도 변하지 않는 플레이 화면의 방향입니다.</summary>
    internal CubeOrientation PlayOrientation => _orientation;

    /// <summary>수동 전환 시작 시 기준이 되는 현재 추적 면과 방향입니다.</summary>
    internal CubePreviewController.View CurrentBaseView => new(CurrentFace, _orientation);

    /// <summary>Space 키 입력 시 복귀할 플레이어 위치 면과 방향입니다.</summary>
    internal CubePreviewController.View PlayerReturnView => _run == null
        ? new(CurrentFace, _orientation)
        : new(CubeBoard.FaceOf(_observerIndex), _observerOrientation);

    /// <summary>맵의 실제 위치를 유지한 채 관찰할 두 면을 준비합니다.</summary>
    /// <param name="from">현재 관찰 면입니다.</param>
    /// <param name="to">인접한 목적 면입니다.</param>
    /// <param name="orientation">목적 면을 표시할 방향입니다.</param>
    /// <param name="screen">눌린 버튼의 화면 방향입니다.</param>
    internal void PreparePreview(FaceType from, FaceType to, CubeOrientation orientation, CubeEdge screen)
    {
        EndBlockedBump();
        CompleteInteraction();
        BeginViewTransition();
        if (_trapFeedback && _player)
        {
            var ground = _run == null && _interaction != null
                ? _faces[(int)CurrentFace].TransformPoint(LocalPosition(_interaction.Player))
                : _player.transform.position;
            _trapFeedback.SuppressImmediate(ground);
        }
        if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
        if (_observer) _observer.enabled = false;
        else if (_player) _player.GetComponent<SpriteRenderer>().enabled = false;
        if (_actor) _actor.GetComponent<SpriteRenderer>().enabled = false;
        PrepareNpcFacing(to, orientation);
        _transition.PrepareFaces(from, to, _faces, orientation, StepVector(screen));
    }

    /// <summary>관찰이 멈춘 면에 맞춰 플레이어와 NPC 표시만 갱신합니다.</summary>
    /// <param name="face">화면에 표시할 면입니다.</param>
    /// <param name="orientation">해당 면의 표시 방향입니다.</param>
    internal void DisplayPreview(FaceType face, CubeOrientation orientation)
    {
        // TODO 현재 화면 회전 버튼을 클릭한 채로 강제 종료하면 여기서 씬을 종료하기 전에 null인 _player에 접속해 null exception이 발생한다.
        if (!_player) return;
        if (_run == null)
        {
            var root = _faces[(int)CurrentFace];
            root.localRotation = Quaternion.AngleAxis(-90f * (face == CurrentFace
                ? orientation.QuarterTurns : _orientation.QuarterTurns), Vector3.forward);
            var ground = root.TransformPoint(LocalPosition(_interaction.Player));
            bool showPlayer = face == CurrentFace;
            _player.GetComponent<SpriteRenderer>().enabled = showPlayer;
            if (_trapFeedback)
                _trapFeedback.SnapStandingState(ground, _interaction.Cells[_interaction.Player], showPlayer);
            else
                _player.transform.position = ground;
            SyncWaterReflection(_interaction.Player, orientation, showPlayer, triggerEntry: false);
            RefreshNpcFacing(face, orientation);
            return;
        }

        var faceRoot = _faces[(int)face];
        faceRoot.localRotation = Quaternion.AngleAxis(-90f * orientation.QuarterTurns, Vector3.forward);
        bool showObserver = CubeBoard.FaceOf(_observerIndex) == face;
        if (_observer)
        {
            _observer.enabled = showObserver;
            if (showObserver)
            {
                var observerPos = faceRoot.TransformPoint(LocalPosition(_observerIndex));
                if (!_trapFeedback) _player.transform.position = observerPos;
                else if (IsObserving) _trapFeedback.SuppressImmediate(observerPos);
                else _trapFeedback.SnapStandingState(observerPos, _interaction.Cells[_observerIndex], active: true);
                SyncWaterReflection(_observerIndex, orientation, !IsObserving, triggerEntry: false);
            }
            else
            {
                if (_trapFeedback && _trapFeedback.IsFeedbackActive)
                    _trapFeedback.SuppressImmediate(_player.transform.position);
                if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            }
        }

        if (IsObserving && _pausedNpc)
        {
            bool showPausedNpc = face == _npcFace && _pausedRotation < 0f;
            _pausedNpc.enabled = showPausedNpc;
            if (showPausedNpc && _actor) _actor.Display(faceRoot.TransformPoint(_pausedNpcLocal));
        }
        else if (_actor)
        {
            var actorRenderer = _actor.GetComponent<SpriteRenderer>();
            bool showNpc = face == CurrentFace;
            actorRenderer.enabled = showNpc;
            if (showNpc) PositionActorOnFace(faceRoot);
        }
    }

    /// <summary>중단된 관찰을 정리하고 조작 가능한 면을 복원합니다.</summary>
    internal void RestorePlayView()
    {
        Focus(CurrentFace, _orientation);
        DisplayPreview(CurrentFace, _orientation);
    }

    /// <summary>수동 회전으로 플레이어 위치 면에 돌아왔을 때 현재 표시 방향을 조작 기준으로 채택합니다.</summary>
    /// <param name="orientation">플레이어 면에 도착한 시점의 화면 방향입니다.</param>
    internal void AdoptPlayerView(CubeOrientation orientation)
    {
        _orientation = orientation;
        if (IsObserving) _observerOrientation = orientation;
    }

    /// <summary>배치 단계에서 마우스가 가리키는 타일의 호버 힌트 조회 결과입니다.</summary>
    internal readonly struct HoverCellInfo
    {
        /// <summary>현재 마우스가 위치한 보드 전체 칸 번호(0~149)입니다.</summary>
        public readonly int CellIndex;
        /// <summary>해당 칸에서 호버 힌트로 표시할 오브젝트 정의입니다.</summary>
        public readonly MapObjectDefinition Definition;
        /// <summary>바람 원소로 이동 가능 상태가 된 장애물이면 true입니다.</summary>
        public readonly bool IsMobile;
        /// <summary>다른 오브젝트 아래에 도착 지점이 함께 겹쳐 있으면 true입니다.</summary>
        public readonly bool HasGoalBelow;

        public HoverCellInfo(int cellIndex, MapObjectDefinition definition, bool isMobile, bool hasGoalBelow)
        {
            CellIndex = cellIndex;
            Definition = definition;
            IsMobile = isMobile;
            HasGoalBelow = hasGoalBelow;
        }
    }

    /// <summary>배치 단계에서 월드 좌표 아래의 플레이어 제외 오브젝트 정보를 조회합니다.</summary>
    /// <param name="worldPosition">카메라에서 변환한 커서의 월드 좌표입니다.</param>
    /// <param name="info">유효한 오브젝트가 있으면 해당 칸의 호버 정보를 반환합니다.</param>
    /// <returns>배치 단계에서 표시 가능한 오브젝트가 있으면 true입니다.</returns>
    internal bool TryGetHoverCell(Vector3 worldPosition, out HoverCellInfo info)
    {
        info = default;
        if (!PlacementActive || _run != null || _interaction == null || _pending != null ||
            IsInteractionPlaying || _viewTransitioning || IsNpcRestarting ||
            (_preview && _preview.IsRotating))
            return false;

        FaceType visibleFace = _preview && _preview.IsPreviewing ? _displayFace : CurrentFace;
        var root = _faces[(int)visibleFace];
        if (!root || !root.gameObject.activeInHierarchy) return false;

        const int center = StageData.FaceSize / 2;
        Vector3 local = root.InverseTransformPoint(worldPosition);
        int col = Mathf.RoundToInt(local.x + center);
        int row = Mathf.RoundToInt(local.y + center);
        if (col < 0 || col >= StageData.FaceSize || row < 0 || row >= StageData.FaceSize) return false;
        if (Mathf.Abs(local.x - (col - center)) > 0.48f || Mathf.Abs(local.y - (row - center)) > 0.48f) return false;

        int index = StageData.GetIndex(visibleFace, col, row);
        var piece = _interaction.Cells[index];
        MapObjectDefinition definition = null;
        bool isMobile = false;
        bool hasGoalBelow = false;

        if (piece != InteractionPiece.Empty)
        {
            definition = DefinitionFor(piece);
            isMobile = _interaction.Mobile[index];
            hasGoalBelow = _interaction.Goals[index];
        }
        else if (_interaction.Goals[index])
        {
            definition = _objectPool.Catalog.Find(MapObjectType.Goal);
        }

        if (!definition || definition.ObjectType == MapObjectType.Player) return false;
        info = new HoverCellInfo(index, definition, isMobile, hasGoalBelow);
        return true;
    }

    /// <summary>막힌 오브젝트를 밀려다 실패하는 연출이 시작될 때 앞칸 인덱스를 알립니다.</summary>
    internal event System.Action<int> BlockedPushStarted;

    /// <summary>막힌 밀기 시도 시 같은 면 앞칸의 대상 오브젝트를 기록합니다.</summary>
    /// <param name="screen">플레이어가 밀기를 시도한 화면 기준 방향입니다.</param>
    internal void PrepareBlockedBump(CubeEdge screen)
    {
        EndBlockedBump();
        if (_interaction == null) return;
        var localDirection = _orientation.ToLocalDirection(screen);
        int target = CubeBoard.Advance(_interaction.Player, localDirection, out _);
        if (CubeBoard.FaceOf(target) == CurrentFace && _objects[target])
        {
            _blockedTargetIndex = target;
            BlockedPushStarted?.Invoke(target);
        }
    }

    /// <summary>막힌 밀기→튕김 연출 중 플레이어와 앞칸 대상의 시각적 위치 오프셋을 적용합니다.</summary>
    /// <param name="screen">밀기를 시도한 화면 기준 방향입니다.</param>
    /// <param name="playerOffset">화면 기준 방향으로 적용할 플레이어 변위(월드 유닛)입니다.</param>
    /// <param name="targetShakeOffset">진행 방향으로 적용할 앞칸 대상 미세 흔들림 변위입니다.</param>
    internal void SampleBlockedBump(CubeEdge screen, float playerOffset, float targetShakeOffset)
    {
        if (_interaction == null || !_player) return;
        var baseGround = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_interaction.Player));
        var displaced = baseGround + StepVector(screen) * playerOffset;
        if (_trapFeedback)
        {
            bool visible = _player.GetComponent<SpriteRenderer>().enabled &&
                (!_preview || !_preview.IsPreviewing);
            _trapFeedback.SetStandingState(displaced, _interaction.Cells[_interaction.Player], visible);
        }
        else
        {
            _player.transform.position = displaced;
        }

        if (_blockedTargetIndex >= 0 && _objects[_blockedTargetIndex])
        {
            var localStep = StepVector(_orientation.ToLocalDirection(screen));
            _objects[_blockedTargetIndex].transform.localPosition =
                LocalPosition(_blockedTargetIndex) + localStep * targetShakeOffset;
        }
    }

    /// <summary>막힌 밀기→튕김 연출 종료 또는 취소 시 플레이어와 앞칸 대상을 원래 논리 좌표로 복원합니다.</summary>
    internal void EndBlockedBump()
    {
        if (_blockedTargetIndex >= 0 && _objects[_blockedTargetIndex])
            _objects[_blockedTargetIndex].transform.localPosition = LocalPosition(_blockedTargetIndex);
        _blockedTargetIndex = -1;
        if (_interaction != null && _player && _run == null)
            SyncPlayerTrapFeedback(snap: false);
    }

    /// <summary>화면 입력을 논리 방향으로 변환하고 한 칸 이동의 전체 시간을 계산합니다.</summary>
    /// <param name="input">화면 기준 이동 입력입니다.</param>
    /// <param name="speed">초당 이동할 칸 수입니다.</param>
    /// <param name="duration">밀기와 진입 회전까지의 시간입니다. 넉백은 생성 웨이브에서 처리합니다.</param>
    /// <returns>이동 계획을 세웠으면 true입니다. 이때만 duration을 사용합니다.</returns>
    public bool TryBeginStep(Vector2 input, float speed, out float duration)
    {
        duration = 0f;
        if (!CanAcceptStep || input == Vector2.zero || speed <= 0f) return false;
        var screen = GetScreenDirection(input);
        ScreenDirection = screen;
        var direction = _orientation.ToLocalDirection(screen);
        _pending = _interaction.Plan(direction, out _plan);
        if (_pending == null) return false;
        _stepOrientation = _orientation;

        _offset = StepVector(screen);
        _halfStep = Mathf.Max(0.0005f, 0.5f / speed);
        _rotationTime = _plan.ChangesFace ? _transition.Duration : 0f;
        _knockbackStarted = false;
        _knockbackEntered = false;
        _knockbackDuration = _pending.HasKnockback ? _player.KnockbackDuration : 0f;
        _knockbackRotationTime = _knockbackDuration > 0f && _pending.Knockback.ChangesFace ? _transition.Duration : 0f;
        duration = 2f * _halfStep + _rotationTime;
        // 부유 오프셋이 누적되지 않도록 출발 기준은 항상 논리 바닥 좌표에서 계산합니다.
        _start = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_interaction.Player));
        _entered = false;
        if (_plan.ChangesFace) _nextOrientation = CubeOrientation.Align(screen, _plan.Arrival);
        _visualPlayer.TrackFills(_pending, _plan.Target, _plan.ChangesFace ? _nextOrientation : _stepOrientation);
        if (_trapFeedback)
        {
            _trapFeedback.BeginStep(_start, _interaction.Cells[_interaction.Player],
                DisplayedPlayerPiece(_plan.Target, _pending.Cells[_plan.Target]));
        }
        if (_plan.ChangesFace)
        {
            PrepareNpcFacing(CubeBoard.FaceOf(_plan.Target), _nextOrientation);
            _transition.Prepare(_plan, _faces, _nextOrientation, _offset, _player.transform, isNpc: false, startGround: _start);
            BeginViewTransition();
        }
        SyncStepWaterReflection(0f, 1f);
        return true;
    }

    /// <summary>화면 또는 면 내부 방향을 해당 좌표계의 한 칸 벡터로 변환합니다.</summary>
    private static Vector3 StepVector(CubeEdge direction) => direction switch
    {
        CubeEdge.North => Vector3.up, CubeEdge.East => Vector3.right,
        CubeEdge.South => Vector3.down, _ => Vector3.left
    };

    /// <summary>일반 이동 또는 모서리 접근, 회전, 도착 이동과 넉백 연출을 시간 순서대로 표시합니다.</summary>
    /// <param name="elapsed">이번 이동의 누적 시간입니다.</param>
    /// <param name="curve">걷기와 아이템 밀기에 사용할 보간 곡선입니다.</param>
    public void AnimateStep(float elapsed, AnimationCurve curve)
    {
        if (!PlacementActive || _pending == null) return;
        if (!_plan.ChangesFace)
        {
            var progress = Mathf.Clamp01(curve.Evaluate(elapsed / (2f * _halfStep)));
            var ground = _start + _offset * progress;
            if (_trapFeedback) _trapFeedback.SampleStep(ground, progress);
            else _player.transform.position = ground;
            SyncStepWaterReflection(progress, 1f);
            AnimatePush(progress);
            return;
        }

        float distance;
        var afterRotation = elapsed - _halfStep - _rotationTime;
        if (elapsed < _halfStep)
        {
            var approach = Mathf.Clamp01(curve.Evaluate(elapsed / _halfStep));
            distance = _transition.ApproachDistance * approach;
            var ground = _start + _offset * distance;
            if (_trapFeedback) _trapFeedback.SampleStep(ground, distance);
            else _player.transform.position = ground;
            SyncStepWaterReflection(distance, 1f);
        }
        else if (afterRotation < 0f)
        {
            var rotated = _transition.Rotate((elapsed - _halfStep) / _rotationTime);
            distance = _transition.WalkProgress;
            if (_trapFeedback) _trapFeedback.SampleStep(rotated, distance, _transition.CurrentScale);
            else _player.transform.position = rotated;
            SyncStepWaterReflection(distance, _transition.CurrentScale);
            AnimatePush(distance);
        }
        else
        {
            EnterFace();
            var entry = Mathf.Clamp01(curve.Evaluate(afterRotation / _halfStep));
            distance = 1f - _transition.ApproachDistance * (1f - entry);
            var ground = TargetPosition() - _offset * (1f - distance);
            if (_trapFeedback) _trapFeedback.SampleStep(ground, distance);
            else _player.transform.position = ground;
            SyncStepWaterReflection(distance, 1f);
            AnimatePush(distance);
        }
        _player.SampleEdgeStep(EdgeGait(distance, elapsed / (2f * _halfStep + _rotationTime)));
    }

    /// <summary>가감속으로 이동량이 작아지는 구간에도 발걸음이 이어지도록 시간과 거리를 섞습니다.</summary>
    private static float EdgeGait(float distance, float time) =>
        Mathf.Lerp(distance, Mathf.Clamp01(time), 0.5f);

    /// <summary>프레임이 건너뛴 경우에도 최종 자세를 맞춘 후 이동을 한 번 확정합니다.</summary>
    public void FinishStep() => FinishStep(true);

    /// <summary>이동 판정과 이력은 한 번만 확정하고 동기식 검사에서는 연출을 생략합니다.</summary>
    /// <param name="animate">현재 면에서 반응을 단계별로 표시할지 정합니다.</param>
    private void FinishStep(bool animate)
    {
        if (!PlacementActive || _pending == null) return;
        if (_plan.ChangesFace)
        {
            EnterFace();
            _player.EndEdgeStep();
        }
        if (_manager) _history.Push((_interaction, _stepOrientation));
        var next = _pending;
        StopPushEffects();
        _pending = null;
        ApplyInteraction(next, animate: animate);
        if (!IsInteractionPlaying)
        {
            FinishKnockback(animate);
            CommitBoard();
        }
        else StartInteraction();
    }

    #endregion

    #region Private Methods

    /// <summary>생성 연출에서 지정한 시점부터 확정된 경로를 따라 플레이어를 밀어냅니다.</summary>
    /// <param name="kbElapsed">넉백 구간 진입 후 경과 시간(초)입니다.</param>
    private void AnimateKnockback(float kbElapsed)
    {
        var knockback = _interaction.Knockback;
        if (!_knockbackStarted)
        {
            _knockbackStarted = true;
            var kbScreen = (CubeEdge)(((int)_interaction.KnockbackDirection + _orientation.QuarterTurns) & 3);
            var facingScreen = (CubeEdge)(((int)kbScreen + 2) & 3);
            _knockbackStart = _faces[(int)CurrentFace].TransformPoint(LocalPosition(knockback.Start));
            _knockbackOffset = StepVector(kbScreen);
            if (_trapFeedback) _trapFeedback.SuppressImmediate(_knockbackStart);
            else _player.transform.position = _knockbackStart;
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            _player.BeginKnockback(facingScreen);
            if (knockback.ChangesFace)
            {
                _knockbackNextOrientation = CubeOrientation.Align(kbScreen, knockback.Arrival);
                PrepareNpcFacing(CubeBoard.FaceOf(knockback.Target), _knockbackNextOrientation);
                _transition.Prepare(knockback, _faces, _knockbackNextOrientation, _knockbackOffset,
                    _player.transform, isNpc: false);
                BeginViewTransition();
            }
        }

        if (!knockback.ChangesFace)
        {
            float t = Mathf.Clamp01(kbElapsed / _knockbackDuration);
            float progress = 1f - (1f - t) * (1f - t);
            _player.transform.position = _knockbackStart + _knockbackOffset * progress;
            return;
        }

        float kbHalf = _knockbackDuration * 0.5f;
        float afterRotation = kbElapsed - kbHalf - _knockbackRotationTime;
        if (kbElapsed < kbHalf)
        {
            float distance = _transition.ApproachDistance * Mathf.Clamp01(kbElapsed / kbHalf);
            _player.transform.position = _knockbackStart + _knockbackOffset * distance;
        }
        else if (afterRotation < 0f)
        {
            _player.transform.position = _transition.Rotate((kbElapsed - kbHalf) / _knockbackRotationTime);
        }
        else
        {
            EnterKnockbackFace();
            float entry = Mathf.Clamp01(afterRotation / kbHalf);
            float distance = 1f - _transition.ApproachDistance * (1f - entry);
            var end = _faces[(int)CurrentFace].TransformPoint(LocalPosition(knockback.Target));
            _player.transform.position = end - _knockbackOffset * (1f - distance);
        }
    }

    /// <summary>회전이 끝난 면과 입력 기준 방향을 확정합니다.</summary>
    private void EnterFace()
    {
        if (_entered) return;
        _entered = true;
        _transition.Complete();
        CurrentFace = CubeBoard.FaceOf(_plan.Target);
        _orientation = _nextOrientation;
    }

    /// <summary>넉백 중 면 경계 회전이 끝난 도착 면과 화면 방향을 확정합니다.</summary>
    private void EnterKnockbackFace()
    {
        if (_knockbackEntered) return;
        _knockbackEntered = true;
        _transition.Complete();
        CurrentFace = CubeBoard.FaceOf(_interaction.Knockback.Target);
        _orientation = _knockbackNextOrientation;
    }

    /// <summary>정상 종료와 스킵 모두 같은 도착 면, 방향, 위치로 복구합니다.</summary>
    /// <param name="allowTrapFeedback">도착 칸이 함정일 때 부유 연출을 켤지 여부입니다.</param>
    /// <param name="snap">강제 완료 시 넉백 도착 높이를 즉시 적용할지 여부입니다.</param>
    private void FinishKnockback(bool allowTrapFeedback = true, bool snap = false)
    {
        if (!_interaction.HasKnockback) return;
        if (_interaction.Knockback.ChangesFace)
        {
            if (_knockbackStarted) EnterKnockbackFace();
            else
            {
                var screen = (CubeEdge)(((int)_interaction.KnockbackDirection + _orientation.QuarterTurns) & 3);
                Focus(CubeBoard.FaceOf(_interaction.Player), CubeOrientation.Align(screen, _interaction.Knockback.Arrival));
            }
            RefreshNpcFacing();
        }
        var ground = _faces[(int)CurrentFace].TransformPoint(LocalPosition(_interaction.Player));
        if (_trapFeedback)
        {
            if (allowTrapFeedback) SyncPlayerTrapFeedback(snap);
            else _trapFeedback.SuppressImmediate(ground);
        }
        else _player.transform.position = ground;
        _player.EndMapMotion();
        RefreshGoalOverlaps();
    }

    /// <summary>현재 확정된 플레이어 위치와 칸 점유물에 맞춰 함정 부유 연출을 동기화합니다.</summary>
    /// <param name="snap">true이면 보간 없이 목표 부유 높이로 즉시 맞춥니다.</param>
    /// <param name="allowFeedback">false이면 동기식 검증이나 관찰 전환을 위해 부유를 즉시 해제합니다.</param>
    private void SyncPlayerTrapFeedback(bool snap, bool allowFeedback = true)
    {
        if (!_player) return;
        if (_interaction == null || _run != null)
        {
            if (_trapFeedback) _trapFeedback.SuppressImmediate(_player.transform.position);
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            return;
        }
        int tile = _interaction.HasKnockback && IsInteractionPlaying
            ? _interaction.Knockback.Start : _interaction.Player;
        var ground = _faces[(int)CubeBoard.FaceOf(tile)].TransformPoint(LocalPosition(tile));
        if (!_trapFeedback)
        {
            _player.transform.position = ground;
            return;
        }
        if (!allowFeedback)
        {
            _trapFeedback.SuppressImmediate(ground);
            if (_waterReflection) _waterReflection.SuppressImmediate(clearEffects: true);
            return;
        }
        bool visible = _player.GetComponent<SpriteRenderer>().enabled &&
            (!_preview || !_preview.IsPreviewing);
        var piece = DisplayedPlayerPiece(tile, _interaction.Cells[tile]);
        if (snap) _trapFeedback.SnapStandingState(ground, piece, visible);
        else _trapFeedback.SetStandingState(ground, piece, visible);
        SyncWaterReflection(tile, _orientation, visible, triggerEntry: !snap);
    }

    /// <summary>지정한 칸과 화면 아래 인접 칸의 물웅덩이 여부에 맞춰 수면 반사와 파문을 동기화합니다.</summary>
    /// <param name="tile">플레이어가 위치한 칸 번호입니다.</param>
    /// <param name="orientation">현재 화면의 회전 기준입니다.</param>
    /// <param name="visible">플레이어가 화면에 표시되어 반사를 켤 수 있으면 true입니다.</param>
    /// <param name="triggerEntry">물웅덩이 진입 파문과 물방울을 재생할지 여부입니다.</param>
    private void SyncWaterReflection(int tile, CubeOrientation orientation, bool visible, bool triggerEntry)
    {
        if (!_waterReflection) return;
        if (!visible || _interaction == null)
        {
            _waterReflection.SuppressImmediate(clearEffects: !visible);
            return;
        }
        bool onPuddle = DisplayedPlayerPiece(tile, _interaction.Cells[tile]) == InteractionPiece.Puddle;
        bool southPuddle = IsSouthPuddle(tile, orientation, _interaction);
        _waterReflection.SetState(onPuddle, southPuddle, active: true, triggerEntry: triggerEntry);
    }

    /// <summary>한 칸 이동 및 면 회전 전 구간에서 물웅덩이 반사의 연속성과 페이드를 갱신합니다.</summary>
    /// <param name="progress">0에서 1 사이의 현재 한 칸 이동 진행률입니다.</param>
    /// <param name="scale">면 회전 축소 배율입니다. 평지 이동에서는 1입니다.</param>
    private void SyncStepWaterReflection(float progress, float scale)
    {
        if (!_waterReflection || _interaction == null || _pending == null) return;
        bool fromOn = _interaction.Cells[_interaction.Player] == InteractionPiece.Puddle;
        bool fromSouth = IsSouthPuddle(_interaction.Player, _stepOrientation, _interaction);
        var targetOrientation = _plan.ChangesFace ? _nextOrientation : _stepOrientation;
        bool toOn = DisplayedPlayerPiece(_plan.Target, _pending.Cells[_plan.Target]) == InteractionPiece.Puddle;
        bool toSouth = IsSouthPuddle(_plan.Target, targetOrientation, _pending);

        bool fromHas = fromOn || fromSouth;
        bool toHas = toOn || toSouth;
        if (!fromHas && !toHas)
        {
            _waterReflection.SetStepState(false, false, 0f, scale);
            return;
        }

        float alpha = 1f;
        if (_plan.ChangesFace)
        {
            if (fromHas && toHas) alpha = 1f;
            else if (fromHas) alpha = 1f - Mathf.InverseLerp(0.25f, 0.65f, progress);
            else alpha = Mathf.InverseLerp(0.35f, 0.75f, progress);
        }
        bool shoreContext = progress < 0.5f ? fromSouth : toSouth;
        _waterReflection.SetStepState(true, shoreContext, alpha, scale);
    }

    /// <summary>화면 아래 물가에 사용할 칸을 같은 면 안에서 찾습니다.</summary>
    /// <param name="tile">플레이어의 기준 칸입니다.</param>
    /// <param name="orientation">해당 면의 화면 방향입니다.</param>
    /// <returns>아래 칸의 인덱스이며 모서리를 넘으면 -1입니다.</returns>
    private static int SouthTile(int tile, CubeOrientation orientation)
    {
        int south = CubeBoard.Advance(tile, orientation.ToLocalDirection(CubeEdge.South), out _);
        return CubeBoard.FaceOf(south) == CubeBoard.FaceOf(tile) ? south : -1;
    }

    /// <summary>현재 화면 방향 기준으로 이미 표시된 아래 칸의 물웅덩이만 반사에 포함합니다.</summary>
    /// <param name="tile">검사 기준 칸 번호입니다.</param>
    /// <param name="orientation">현재 화면 방향입니다.</param>
    /// <param name="board">출발 또는 도착 상태를 읽을 보드입니다.</param>
    /// <returns>같은 면의 화면 아래 인접 칸이 물웅덩이이면 true입니다.</returns>
    private bool IsSouthPuddle(int tile, CubeOrientation orientation, InteractionBoard board)
    {
        int south = SouthTile(tile, orientation);
        return south >= 0 && _visualPlayer.SouthFill?.Tile != south && board.Cells[south] == InteractionPiece.Puddle;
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
        tile.sortingOrder = -2;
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
