using System;
using UnityEngine;

/// <summary>배치할 오브젝트 한 종류의 분류, 원본 Prefab과 보관 정책을 정의합니다.</summary>
[CreateAssetMenu(fileName = "MapObjectDefinition", menuName = "Game/Map Object Definition")]
public sealed class MapObjectDefinition : ScriptableObject
{
    #region Constants and Fields

    // 편집 도구에서 정의를 구분하는 이름입니다.
    [Tooltip("브러시에 표시할 이름을 입력하세요.")]
    [SerializeField] private string _displayName;
    // 세부 번호 해석과 풀 사용 여부를 결정합니다.
    [Tooltip("스테이지에 저장할 점유 종류를 선택하세요.")]
    [SerializeField] private MapObjectType _objectType;
    // 인스턴스 생성과 풀 구분의 기준입니다.
    [Tooltip("루트에 MapObject가 있는 프리팹을 지정하세요.")]
    [SerializeField] private MapObject _prefab;

    [Header("선택한 종류에 해당하는 항목만 사용")]
    // 상호작용 벽의 직렬화 번호를 결정합니다.
    [Tooltip("상호작용 벽일 때 사용할 종류입니다.")]
    [SerializeField] private InteractableWallType _wallType;
    // 함정의 직렬화 번호를 결정합니다.
    [Tooltip("함정일 때 사용할 종류입니다.")]
    [SerializeField] private DigType _digType;
    // 아이템의 직렬화 번호를 결정합니다.
    [Tooltip("아이템일 때 사용할 종류입니다.")]
    [SerializeField] private ItemType _itemType;

    [Header("Wall, Dig, Item 전용")]
    // 풀 초기화 시 준비할 수량입니다.
    [Tooltip("최대 보관 수 이하로 설정하세요. 0이면 미리 생성하지 않습니다.")]
    [SerializeField, Min(0)] private int _prewarmCount;
    // 반환된 인스턴스의 보관 한도입니다.
    [Tooltip("동시 대여 수와 무관한 최대 보관 수입니다. 1 이상으로 설정하세요.")]
    [SerializeField, Min(1)] private int _maxPoolSize = 30;

    [Header("호버 힌트")]
    [Tooltip("배치 단계에서 마우스를 올렸을 때 표시할 기본 설명입니다. 본문의 오브젝트 명칭은 분류 색상으로 자동 강조됩니다.")]
    [SerializeField, TextArea(2, 4)] private string _tooltipDescription;
    [Tooltip("바람 원소로 이동 가능 상태가 된 장애물에 표시할 설명입니다. 비워 두면 기본 설명을 사용합니다.")]
    [SerializeField, TextArea(2, 4)] private string _mobileTooltipDescription;

    // 대여 때마다 델리게이트를 새로 만들지 않도록 Bind를 보관합니다.
    private Action<MapObject> _configure;

    #endregion

    #region Public Properties

    /// <summary>편집 도구에 표시할 이름입니다.</summary>
    public string DisplayName => _displayName;
    /// <summary>마우스 호버 힌트에 표시할 기본 설명입니다.</summary>
    public string TooltipDescription => _tooltipDescription;
    /// <summary>이동 가능 상태의 장애물에 표시할 설명입니다. 비어 있으면 기본 설명을 사용합니다.</summary>
    public string MobileTooltipDescription => _mobileTooltipDescription;
    /// <summary>세부 종류를 해석할 기준 분류입니다.</summary>
    public MapObjectType ObjectType => _objectType;
    /// <summary>배치할 인스턴스의 원본입니다.</summary>
    public MapObject Prefab => _prefab;
    /// <summary>풀 초기화 시 미리 확보할 수량입니다.</summary>
    public int PrewarmCount => _prewarmCount;
    /// <summary>반환 후 풀에 남겨 둘 최대 수량입니다.</summary>
    public int MaxPoolSize => _maxPoolSize;
    /// <summary>이 분류의 인스턴스를 풀에서 재사용하면 true입니다.</summary>
    public bool IsPooled => _objectType is MapObjectType.StaticWall or MapObjectType.InteractableWall
        or MapObjectType.Dig or MapObjectType.Item;

    /// <summary>종류별 enum의 직렬화 값입니다. 세부 구분이 없는 종류는 0입니다.</summary>
    public int Subtype => _objectType switch
    {
        MapObjectType.InteractableWall => (int)_wallType,
        MapObjectType.Dig => (int)_digType,
        MapObjectType.Item => (int)_itemType,
        _ => 0
    };

    #endregion

    #region Internal Properties

    /// <summary>대여한 인스턴스에 이 정의를 연결할 초기화 콜백입니다.</summary>
    internal Action<MapObject> Configure => _configure ??= Bind;

    #endregion

    #region Private Methods

    /// <summary>활성화 전에 이번 배치의 정의를 전달합니다.</summary>
    /// <param name="instance">풀에서 꺼낸 오브젝트입니다.</param>
    private void Bind(MapObject instance) => instance.Definition = this;

    #endregion
}
