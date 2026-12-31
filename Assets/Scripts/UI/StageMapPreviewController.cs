using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>스테이지 선택 화면에서 게임 로직이나 저장 없이 5x5 단면 맵 미리보기와 드래그 면 전환을 표시합니다.</summary>
[DisallowMultipleComponent]
public sealed class StageMapPreviewController : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    #region Constants and Fields

    /// <summary>프리팹 인스턴스를 생성하지 않고 기본 스프라이트와 색상만 보관합니다.</summary>
    private readonly struct SpriteVisual
    {
        public readonly Sprite Sprite;
        public readonly Color Color;

        public SpriteVisual(Sprite sprite, Color color)
        {
            Sprite = sprite;
            Color = color;
        }
    }

    /// <summary>재사용할 25칸 타일의 UI 이미지 참조 묶음입니다.</summary>
    private sealed class PreviewCellView
    {
        public RectTransform Root;
        public Image Floor;
        public RectTransform IconRect;
        public Image Icon;
        public RectTransform NpcArrowRect;
        public Image NpcArrow;
    }

    [Header("연결 참조")]
    [Tooltip("선택한 스테이지 변경 이벤트를 제공하는 스테이지 선택 컨트롤러입니다.")]
    [SerializeField] private StageSelectUIController _selectController;
    [Tooltip("오브젝트별 기본 프리팹 스프라이트를 조회할 MapObjectCatalog 에셋입니다.")]
    [SerializeField] private MapObjectCatalog _objectCatalog;
    [Tooltip("5x5 바닥 칸에 표시할 기본 타일 스프라이트입니다.")]
    [SerializeField] private Sprite _tileSprite;
    [Tooltip("NPC 칸에 출발 방향을 표시할 작은 화살표 스프라이트입니다.")]
    [SerializeField] private Sprite _npcArrowSprite;
    [Tooltip("25칸 격자를 배치할 미리보기 뷰포트 RectTransform입니다. 비워 두면 자신을 사용합니다.")]
    [SerializeField] private RectTransform _gridContainer;
    [Tooltip("현재 보고 있는 큐브 면을 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _faceLabelText;
    [Tooltip("미리보기가 준비되면 자동으로 숨길 기존 안내 문구 오브젝트입니다.")]
    [SerializeField] private GameObject _placeholderHint;

    [Header("표시 비율 설정")]
    [Tooltip("바닥 타일 한 칸 대비 프리팹 기본 스프라이트의 표시 크기 비율입니다. 인스펙터에서 실시간 조절할 수 있습니다.")]
    [SerializeField, Range(0.2f, 1f)] private float _objectScale = 0.55f;
    [Tooltip("바닥 타일 사이의 간격(px)입니다.")]
    [SerializeField, Range(0f, 16f)] private float _tileGap = 4f;
    [Tooltip("미리보기 뷰포트 안쪽 여백(px)입니다.")]
    [SerializeField, Range(0f, 24f)] private float _gridPadding = 10f;
    [Tooltip("바닥 타일 한 칸 대비 NPC 출발 방향 화살표의 크기 비율입니다.")]
    [SerializeField, Range(0.15f, 0.5f)] private float _npcArrowScale = 0.26f;
    [Tooltip("NPC 출발 방향 화살표 색상입니다.")]
    [SerializeField] private Color _npcArrowColor = new(1f, 0.92f, 0.35f, 0.95f);

    [Header("드래그 조작 설정")]
    [Tooltip("인접 면으로 전환하기 위한 최소 드래그 거리(px)입니다.")]
    [SerializeField, Min(10f)] private float _dragThreshold = 60f;
    [Tooltip("꺼 두면 왼쪽으로 드래그할 때 오른쪽 면으로 전환합니다. 켜면 드래그 방향과 같은 쪽 면으로 전환합니다.")]
    [SerializeField] private bool _invertDragDirection;

    // 면 상태와 회전 좌표 변환을 담당하는 읽기 전용 모델입니다.
    private readonly CubeMapPreviewModel _model = new();
    // (분류, 세부 번호)별 프리팹 기본 스프라이트 캐시입니다.
    private readonly Dictionary<(MapObjectType, int), SpriteVisual> _visuals = new();
    // 한 번 생성해 스테이지와 면이 바뀔 때마다 재사용하는 25칸 UI 슬롯입니다.
    private PreviewCellView[] _cells;
    // 현재 드래그 제스처의 시작 위치와 이번 드래그에서 이미 전환했는지 여부입니다.
    private Vector2 _dragStartPosition;
    private bool _dragConsumed;
    // 초기화 완료 후 인스펙터 실시간 변경을 반영하기 위한 플래그입니다.
    private bool _initialized;

    #endregion

    #region Public Properties

    /// <summary>현재 미리보기 중인 스테이지 원본입니다.</summary>
    public StageData CurrentStage => _model.CurrentStage;
    /// <summary>현재 미리보기 중인 큐브 면입니다.</summary>
    public FaceType CurrentFace => _model.CurrentFace;
    /// <summary>현재 미리보기 면의 화면 회전 상태입니다.</summary>
    public CubeOrientation CurrentOrientation => _model.Orientation;
    /// <summary>타일 대비 프리팹 기본 스프라이트의 표시 크기 비율입니다.</summary>
    public float ObjectScale => _objectScale;
    /// <summary>현재 면 표시 문구("현재 면 : F (앞면)" 등)입니다.</summary>
    public string FaceDisplayLabel => _model.FaceDisplayLabel;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>스프라이트 캐시와 25칸 재사용 UI 격자를 한 번만 구성합니다.</summary>
    private void Awake()
    {
        if (!_gridContainer) _gridContainer = GetComponent<RectTransform>();
        BuildVisualCache();
        BuildGridSlots();
        _initialized = true;
    }

    /// <summary>스테이지 선택 컨트롤러의 변경 이벤트를 구독합니다.</summary>
    private void OnEnable()
    {
        if (_selectController)
            _selectController.SelectedStageChanged += HandleStageChanged;
    }

    /// <summary>컨트롤러가 이미 첫 스테이지를 확정했다면 즉시 미리보기를 동기화합니다.</summary>
    private void Start()
    {
        if (_selectController && _selectController.CurrentStage && CurrentStage != _selectController.CurrentStage)
            HandleStageChanged(_selectController.CurrentStage);
    }

    /// <summary>비활성화 시 이벤트 구독을 해제합니다.</summary>
    private void OnDisable()
    {
        if (_selectController)
            _selectController.SelectedStageChanged -= HandleStageChanged;
    }

    /// <summary>에디터 PlayMode에서 인스펙터 비율 값을 바꿀 때 즉시 미리보기 레이아웃에 반영합니다.</summary>
    private void OnValidate()
    {
        if (!_initialized || !Application.isPlaying || _cells == null) return;
        ApplyGridLayout();
    }

    #endregion

    #region Public Methods

    /// <summary>지정한 스테이지의 플레이어 시작 면으로 미리보기를 갱신합니다.</summary>
    /// <param name="stage">미리보기에 표시할 스테이지 원본입니다.</param>
    public void ShowStage(StageData stage)
    {
        _model.SetStage(stage);
        RefreshView();
    }

    /// <summary>지정한 화면 방향의 인접 면으로 미리보기를 한 칸 전환합니다.</summary>
    /// <param name="screenDirection">전환할 인접 면의 화면 방향입니다.</param>
    /// <returns>면 전환에 성공하면 true입니다.</returns>
    public bool TryStepFace(CubeEdge screenDirection)
    {
        if (!_model.Step(screenDirection)) return false;
        RefreshView();
        return true;
    }

    /// <summary>드래그 시작 좌표를 기록합니다.</summary>
    /// <param name="eventData">포인터 이벤트 데이터입니다.</param>
    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragStartPosition = eventData.position;
        _dragConsumed = false;
    }

    /// <summary>임계 거리 이상 드래그하면 주축 방향의 인접 면으로 한 번 전환합니다.</summary>
    /// <param name="eventData">포인터 이벤트 데이터입니다.</param>
    public void OnDrag(PointerEventData eventData)
    {
        if (_dragConsumed || !CurrentStage) return;
        var delta = eventData.position - _dragStartPosition;
        if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) < _dragThreshold) return;

        var direction = ResolveDragDirection(delta);
        _dragConsumed = true;
        TryStepFace(direction);
    }

    /// <summary>드래그 종료 시 전환 잠금을 해제합니다.</summary>
    /// <param name="eventData">포인터 이벤트 데이터입니다.</param>
    public void OnEndDrag(PointerEventData eventData) => _dragConsumed = false;

    #endregion

    #region Private Methods

    /// <summary>선택 화면에서 스테이지가 변경될 때 미리보기를 새 스테이지 시작 면으로 갱신합니다.</summary>
    /// <param name="stage">새로 선택된 스테이지 원본입니다.</param>
    private void HandleStageChanged(StageData stage) => ShowStage(stage);

    /// <summary>드래그 벡터의 주축을 인접 면 전환 방향으로 변환합니다.</summary>
    /// <param name="delta">드래그 시작점 대비 현재 포인터 변위입니다.</param>
    /// <returns>전환할 인접 면의 화면 방향입니다.</returns>
    private CubeEdge ResolveDragDirection(Vector2 delta)
    {
        var raw = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
            ? (delta.x > 0f ? CubeEdge.East : CubeEdge.West)
            : (delta.y > 0f ? CubeEdge.North : CubeEdge.South);
        // 기본 스와이프 모드에서는 왼쪽으로 끌면 오른쪽 면이 화면에 들어오도록 반대 방향 면으로 이동합니다.
        return _invertDragDirection ? raw : (CubeEdge)(((int)raw + 2) & 3);
    }

    /// <summary>카탈로그의 각 프리팹 루트 SpriteRenderer에서 기본 스프라이트와 색상을 한 번만 수집합니다.</summary>
    private void BuildVisualCache()
    {
        _visuals.Clear();
        if (!_objectCatalog) return;
        var defs = _objectCatalog.Definitions;
        for (int i = 0; i < defs.Count; i++)
        {
            var def = defs[i];
            if (!def || !def.Prefab) continue;
            var renderer = def.Prefab.GetComponent<SpriteRenderer>();
            if (!renderer || !renderer.sprite) continue;
            _visuals[(def.ObjectType, def.Subtype)] = new SpriteVisual(renderer.sprite, renderer.color);
        }
    }

    /// <summary>5x5 단면 표시용 UI 슬롯 25개를 미리 생성합니다.</summary>
    private void BuildGridSlots()
    {
        const int size = StageData.FaceSize;
        _cells = new PreviewCellView[size * size];

        var boardGo = new GameObject("PreviewGrid", typeof(RectTransform));
        boardGo.layer = gameObject.layer;
        var boardRt = boardGo.GetComponent<RectTransform>();
        boardRt.SetParent(_gridContainer, false);
        boardRt.anchorMin = Vector2.zero;
        boardRt.anchorMax = Vector2.one;
        boardRt.offsetMin = Vector2.zero;
        boardRt.offsetMax = Vector2.zero;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int idx = y * size + x;
                var slotGo = new GameObject($"Cell_{x}_{y}", typeof(RectTransform), typeof(Image));
                slotGo.layer = gameObject.layer;
                var slotRt = slotGo.GetComponent<RectTransform>();
                slotRt.SetParent(boardRt, false);
                slotRt.anchorMin = new Vector2(0.5f, 0.5f);
                slotRt.anchorMax = new Vector2(0.5f, 0.5f);
                slotRt.pivot = new Vector2(0.5f, 0.5f);

                var floorImg = slotGo.GetComponent<Image>();
                floorImg.sprite = _tileSprite;
                floorImg.color = _tileSprite ? Color.white : new Color(0.55f, 0.62f, 0.45f, 0.9f);
                floorImg.raycastTarget = false;

                var iconGo = new GameObject("ObjectSprite", typeof(RectTransform), typeof(Image));
                iconGo.layer = gameObject.layer;
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.SetParent(slotRt, false);
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;

                var iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;

                var arrowGo = new GameObject("NpcDirection", typeof(RectTransform), typeof(Image));
                arrowGo.layer = gameObject.layer;
                var arrowRt = arrowGo.GetComponent<RectTransform>();
                arrowRt.SetParent(slotRt, false);
                arrowRt.anchorMin = new Vector2(0.5f, 0.5f);
                arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
                arrowRt.pivot = new Vector2(0.5f, 0.5f);

                var arrowImg = arrowGo.GetComponent<Image>();
                arrowImg.sprite = _npcArrowSprite;
                arrowImg.color = _npcArrowColor;
                arrowImg.preserveAspect = true;
                arrowImg.raycastTarget = false;
                arrowImg.enabled = false;

                _cells[idx] = new PreviewCellView
                {
                    Root = slotRt,
                    Floor = floorImg,
                    IconRect = iconRt,
                    Icon = iconImg,
                    NpcArrowRect = arrowRt,
                    NpcArrow = arrowImg
                };
            }
        }

        ApplyGridLayout();
    }

    /// <summary>뷰포트 크기와 인스펙터 비율 설정에 맞춰 25칸 타일과 축소 오브젝트 크기를 배치합니다.</summary>
    private void ApplyGridLayout()
    {
        if (_cells == null || !_gridContainer) return;
        const int size = StageData.FaceSize;
        var rect = _gridContainer.rect;
        float side = Mathf.Min(rect.width > 0f ? rect.width : _gridContainer.sizeDelta.x,
            rect.height > 0f ? rect.height : _gridContainer.sizeDelta.y);
        float usable = Mathf.Max(50f, side - _gridPadding * 2f - _tileGap * (size - 1));
        float cellSize = usable / size;
        float stride = cellSize + _tileGap;
        float halfSpan = stride * (size - 1) * 0.5f;
        float iconSize = cellSize * _objectScale;
        float arrowSize = cellSize * _npcArrowScale;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var cell = _cells[y * size + x];
                cell.Root.anchoredPosition = new Vector2(x * stride - halfSpan, y * stride - halfSpan);
                cell.Root.sizeDelta = new Vector2(cellSize, cellSize);
                cell.IconRect.sizeDelta = new Vector2(iconSize, iconSize);
                cell.NpcArrowRect.sizeDelta = new Vector2(arrowSize, arrowSize * 0.72f);
            }
        }

        if (CurrentStage) UpdateNpcArrowPositions(cellSize);
    }

    /// <summary>현재 모델의 스테이지와 면 데이터를 25칸 스프라이트와 면 표기에 반영합니다.</summary>
    private void RefreshView()
    {
        bool hasStage = CurrentStage && CurrentStage.HasValidSize;
        if (_placeholderHint) _placeholderHint.SetActive(!hasStage);
        if (_faceLabelText) _faceLabelText.text = hasStage ? _model.FaceDisplayLabel : "현재 면 : -";
        if (_cells == null) return;

        ApplyGridLayout();
        const int size = StageData.FaceSize;
        var npcDir = _model.GetNpcScreenDirection();

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var view = _cells[y * size + x];
                view.Floor.enabled = hasStage;
                view.Icon.enabled = false;
                view.NpcArrow.enabled = false;
                if (!hasStage) continue;

                var cellData = _model.GetCellAtScreen(x, y);
                if (cellData.Occupant == MapObjectType.None) continue;

                if (_visuals.TryGetValue((cellData.Occupant, cellData.Subtype), out var visual))
                {
                    view.Icon.sprite = visual.Sprite;
                    view.Icon.color = visual.Color;
                    view.Icon.enabled = true;
                }

                if (cellData.Occupant == MapObjectType.Npc && _npcArrowSprite)
                {
                    view.NpcArrow.color = _npcArrowColor;
                    view.NpcArrow.enabled = true;
                    PositionNpcArrow(view.NpcArrowRect, view.Root.sizeDelta.x, npcDir);
                }
            }
        }
    }

    /// <summary>NPC 타일에서 출발 방향 가장자리에 맞춰 작은 방향 화살표를 배치합니다.</summary>
    /// <param name="cellSize">타일 한 칸 크기(px)입니다.</param>
    private void UpdateNpcArrowPositions(float cellSize)
    {
        var npcDir = _model.GetNpcScreenDirection();
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i].NpcArrow.enabled)
                PositionNpcArrow(_cells[i].NpcArrowRect, cellSize, npcDir);
        }
    }

    /// <summary>화면 기준 NPC 출발 방향에 맞게 화살표 오프셋과 회전을 적용합니다.</summary>
    /// <param name="arrowRect">배치할 화살표 RectTransform입니다.</param>
    /// <param name="cellSize">타일 한 칸 크기(px)입니다.</param>
    /// <param name="screenDirection">현재 화면 기준 NPC 출발 방향입니다.</param>
    private static void PositionNpcArrow(RectTransform arrowRect, float cellSize, CubeEdge screenDirection)
    {
        float offset = cellSize * 0.34f;
        Vector2 pos = screenDirection switch
        {
            CubeEdge.North => new Vector2(0f, offset),
            CubeEdge.East => new Vector2(offset, 0f),
            CubeEdge.South => new Vector2(0f, -offset),
            _ => new Vector2(-offset, 0f)
        };
        float zAngle = screenDirection switch
        {
            CubeEdge.North => 0f,
            CubeEdge.East => -90f,
            CubeEdge.South => 180f,
            _ => 90f
        };
        arrowRect.anchoredPosition = pos;
        arrowRect.localEulerAngles = new Vector3(0f, 0f, zAngle);
    }

    #endregion
}
