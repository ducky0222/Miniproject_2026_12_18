using System;
using UnityEngine;

/// <summary>배치할 오브젝트 한 종류의 분류, 원본 Prefab과 보관 정책을 정의합니다.</summary>
[CreateAssetMenu(fileName = "MapObjectDefinition", menuName = "Game/Map Object Definition")]
public sealed class MapObjectDefinition : ScriptableObject
{
    #region Constants and Fields

    [SerializeField] private string _displayName;
    [SerializeField] private MapObjectType _objectType;
    [SerializeField] private MapObject _prefab;

    [Header("선택한 종류에 해당하는 항목만 사용")]
    [SerializeField] private InteractableWallType _wallType;
    [SerializeField] private DigType _digType;
    [SerializeField] private ItemType _itemType;

    [Header("Wall, Dig, Item 전용")]
    [SerializeField, Min(0)] private int _prewarmCount;
    [SerializeField, Min(1)] private int _maxPoolSize = 30;

    private Action<MapObject> _configure;

    #endregion

    #region Public Properties

    public string DisplayName => _displayName;
    public MapObjectType ObjectType => _objectType;
    public MapObject Prefab => _prefab;
    public int PrewarmCount => _prewarmCount;
    public int MaxPoolSize => _maxPoolSize;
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

    internal Action<MapObject> Configure => _configure ??= Bind;

    #endregion

    #region Private Methods

    /// <summary>활성화 전에 이번 배치의 정의를 전달합니다.</summary>
    /// <param name="instance">풀에서 꺼낸 오브젝트입니다.</param>
    private void Bind(MapObject instance) => instance.Definition = this;

    #endregion
}
