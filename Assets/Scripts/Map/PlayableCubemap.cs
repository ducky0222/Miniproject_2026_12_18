using System;
using UnityEngine;
using static StageData;

public sealed class PlayableCubemap : MonoBehaviour
{
    #region Constants and Fields

    [SerializeField] private StageData _stage;
    [SerializeField] private Movement2D _player;
    [SerializeField] private Pushable2D _boxTemplate;
    [SerializeField] private Transform _wallTemplate;
    [SerializeField] private Sprite _tileSprite;
    [SerializeField] private Material _tileMaterial;

    private readonly Transform[] _faces = new Transform[6];
    private readonly Pushable2D[] _boxes = new Pushable2D[CellCount];
    private CubeBoard _board;
    private int _boxTarget = -1;
    private Pushable2D _pendingBox;
    private Vector2 _heldInput;
    private CubeEdge _direction;

    #endregion

    #region Public Properties

    public FaceType CurrentFace { get; private set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>스테이지 초기 배치를 복사하고 시작 면만 활성화합니다.</summary>
    private void Awake()
    {
        if (!_stage || !_player || !_boxTemplate || !_wallTemplate || !_tileSprite || !_tileMaterial)
        {
            Debug.LogError("PlayableCubemap의 Scene 참조를 확인하세요.", this);
            return;
        }

        var cells = new MapObjectType[CellCount];
        var playerCount = 0;
        var start = 0;
        for (var i = 0; i < CellCount; i++)
        {
            cells[i] = _stage.GetOccupant(CubeBoard.FaceOf(i), i % FaceSize, i / FaceSize % FaceSize);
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

        for (var i = 0; i < CellCount; i++) CreateCell(i, cells[i]);
        FinishStep();
    }

    #endregion

    #region Public Methods

    /// <summary>키를 유지하는 동안 모서리에서 바뀐 진행 방향을 이어갑니다.</summary>
    /// <param name="input">현재 입력 벡터입니다.</param>
    public void ReadDirection(Vector2 input)
    {
        var axis = input == Vector2.zero ? Vector2.zero :
            Mathf.Abs(input.x) >= Mathf.Abs(input.y)
                ? Vector2.right * Mathf.Sign(input.x)
                : Vector2.up * Mathf.Sign(input.y);
        if (_heldInput == axis) return;

        _heldInput = axis;
        _direction = axis.x > 0 ? CubeEdge.East : axis.x < 0 ? CubeEdge.West :
            axis.y > 0 ? CubeEdge.North : CubeEdge.South;
    }

    /// <summary>논리 이동을 확정하고 출발 면에서 보간할 대상을 반환합니다.</summary>
    /// <param name="offset">화면에서 한 칸 이동할 거리입니다.</param>
    /// <param name="box">출발 면에 보이는 상자입니다.</param>
    public bool TryBeginStep(out Vector2 offset, out Pushable2D box)
    {
        offset = _direction switch
        {
            CubeEdge.North => Vector2.up,
            CubeEdge.East => Vector2.right,
            CubeEdge.South => Vector2.down,
            _ => Vector2.left
        };
        box = null;
        if (_board == null || _heldInput == Vector2.zero ||
            !_board.TryStep(_direction, out var arrival, out _boxTarget)) return false;

        _direction = arrival;
        if (_boxTarget < 0) return true;
        var source = _board.PlayerIndex;
        _pendingBox = _boxes[source];
        _boxes[source] = null;
        _boxes[_boxTarget] = _pendingBox;
        if (CubeBoard.FaceOf(source) == CurrentFace) box = _pendingBox;
        return true;
    }

    /// <summary>보간이 끝나면 상자와 플레이어를 도착 칸에 맞추고 표시 면을 전환합니다.</summary>
    public void FinishStep()
    {
        if (_pendingBox)
        {
            Place(_pendingBox.transform, _boxTarget);
            _pendingBox = null;
        }

        var next = CubeBoard.FaceOf(_board.PlayerIndex);
        if (CurrentFace != next) _faces[(int)CurrentFace].gameObject.SetActive(false);
        CurrentFace = next;
        _player.transform.position = transform.TransformPoint(LocalPosition(_board.PlayerIndex));
        _faces[(int)next].gameObject.SetActive(true);
    }

    #endregion

    #region Private Methods

    /// <summary>바닥과 해당 칸의 벽 또는 상자를 생성합니다.</summary>
    /// <param name="index">전체 배열의 칸 번호입니다.</param>
    /// <param name="occupant">초기 점유 종류입니다.</param>
    private void CreateCell(int index, MapObjectType occupant)
    {
        var tile = new GameObject("Floor").AddComponent<SpriteRenderer>();
        tile.sprite = _tileSprite;
        tile.sharedMaterial = _tileMaterial;
        tile.sortingOrder = -1;
        tile.color = index % 2 == 0 ? new Color(0.19f, 0.24f, 0.31f) : new Color(0.22f, 0.28f, 0.36f);
        tile.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
        Place(tile.transform, index);

        switch (occupant)
        {
            case MapObjectType.Wall:
            {
                var wall = Instantiate(_wallTemplate);
                wall.name = "Wall";
                wall.localScale = new Vector3(0.96f, 0.96f, 1f);
                Place(wall, index);
                break;
            }
            case MapObjectType.Pushable:
                _boxes[index] = Instantiate(_boxTemplate);
                _boxes[index].name = "Box";
                Place(_boxes[index].transform, index);
                break;
            case MapObjectType.None:
            case MapObjectType.Player:
            default:
                //TODO
                break;
        }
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
        const int center = FaceSize / 2;
        // ReSharper disable once PossibleLossOfFraction
        return new Vector3(index % FaceSize - center, index / FaceSize % FaceSize - center, 0f);
    }

    #endregion
}
