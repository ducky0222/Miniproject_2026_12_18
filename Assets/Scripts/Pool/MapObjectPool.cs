using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>카탈로그의 벽, 함정, 아이템을 Prefab별로 재사용하고 나머지는 개별 배치합니다.</summary>
[DisallowMultipleComponent]
public sealed class MapObjectPool : MonoBehaviour
{
    #region Constants and Fields

    // 풀 구성과 배치 정의 조회에 사용합니다.
    [Tooltip("스테이지에서 사용하는 정의가 등록된 카탈로그를 연결하세요.")]
    [SerializeField] private MapObjectCatalog _catalog;
    // 동일한 원본 프리팹을 키로 풀을 공유합니다.
    private readonly Dictionary<MapObject, ComponentPool<MapObject>> _pools = new();
    // 풀을 사용하지 않아 별도로 해제할 인스턴스입니다.
    private readonly HashSet<MapObject> _individuals = new();
    // 개별 생성 중 활성화 시점을 늦추는 임시 부모입니다.
    private Transform _staging;
    // 풀 초기화를 중복 실행하지 않도록 완료 여부를 기록합니다.
    private bool _initialized;

    #endregion

    #region Public Properties

    /// <summary>배치할 정의를 조회하는 카탈로그입니다.</summary>
    public MapObjectCatalog Catalog => _catalog;
    /// <summary>현재 생성된 프리팹별 풀의 개수입니다.</summary>
    public int PoolCount => _pools.Count;

    #endregion

    #region Public Methods

    /// <summary>등록된 정의로 배치합니다. NPC, Player, Goal에는 매번 새 인스턴스를 사용합니다.</summary>
    /// <param name="definition">카탈로그에 등록된 배치 정의입니다.</param>
    /// <param name="parent">배치할 면의 Transform입니다.</param>
    /// <param name="localPosition">면 기준 배치 좌표입니다.</param>
    /// <returns>지정한 정의와 위치로 초기화한 인스턴스입니다.</returns>
    public MapObject Get(MapObjectDefinition definition, Transform parent, Vector3 localPosition)
    {
        Initialize();
        if (!definition || _catalog.Find(definition.ObjectType, definition.Subtype) != definition)
            throw new ArgumentException("등록된 배치 정의가 필요합니다.", nameof(definition));

        if (definition.IsPooled)
            return GetPool(definition).Get(parent, localPosition, definition.Configure);

        if (!_staging)
        {
            var holder = new GameObject("Placement");
            holder.SetActive(false);
            _staging = holder.transform;
            _staging.SetParent(transform, false);
        }
        var item = Instantiate(definition.Prefab, _staging, false);
        item.gameObject.SetActive(false);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = localPosition;
        item.Definition = definition;
        item.OnRent();
        _individuals.Add(item);
        item.gameObject.SetActive(true);
        return item;
    }

    /// <summary>해당 Prefab의 풀로 반환하거나 개별 배치한 오브젝트를 제거합니다.</summary>
    /// <param name="item">이 관리자가 배치한 인스턴스입니다.</param>
    public void Release(MapObject item)
    {
        if (!item) throw new ArgumentNullException(nameof(item));
        if (_individuals.Remove(item))
        {
            RemoveIndividual(item);
            return;
        }

        var definition = item.Definition;
        if (!definition || !definition.IsPooled || !_pools.TryGetValue(definition.Prefab, out var pool))
            throw new InvalidOperationException("이 관리자의 대여 인스턴스가 아닙니다.");
        pool.Release(item);
    }

    /// <summary>현재 대여 중인 오브젝트를 유지하고 각 풀의 미사용 인스턴스만 정리합니다.</summary>
    public void Clear()
    {
        foreach (var pool in _pools.Values) pool.Clear();
    }

    #endregion

    #region Private Methods

    /// <summary>카탈로그 검증 후 사전 생성 수가 있는 Prefab만 준비합니다.</summary>
    private void Initialize()
    {
        if (_initialized) return;
        if (!_catalog) throw new InvalidOperationException("MapObjectCatalog를 연결하세요.");
        if (!_catalog.Validate(out var error)) throw new InvalidOperationException(error);

        foreach (var definition in _catalog.Definitions)
        {
            if (definition.IsPooled && definition.PrewarmCount > 0)
                GetPool(definition).Prewarm(definition.PrewarmCount);
        }
        _initialized = true;
    }

    /// <summary>같은 Prefab을 사용하는 정의에 하나의 풀을 제공합니다.</summary>
    /// <param name="definition">풀 대상 정의입니다.</param>
    /// <returns>지정한 정의의 원본 프리팹에 대응하는 풀입니다.</returns>
    private ComponentPool<MapObject> GetPool(MapObjectDefinition definition)
    {
        var prefab = definition.Prefab;
        if (_pools.TryGetValue(prefab, out var pool)) return pool;
        pool = new ComponentPool<MapObject>(prefab, transform, definition.MaxPoolSize);
        _pools.Add(prefab, pool);
        return pool;
    }

    /// <summary>풀 대상이 아닌 개별 인스턴스의 배치를 종료합니다.</summary>
    /// <param name="item">제거할 인스턴스입니다.</param>
    private static void RemoveIndividual(MapObject item)
    {
        item.OnReturn();
        item.gameObject.SetActive(false);
        Destroy(item.gameObject);
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>Scene에서 지정한 카탈로그를 준비합니다.</summary>
    private void Awake() => Initialize();

    /// <summary>관리자가 제거될 때 보관 중인 객체와 다른 면에 배치된 객체를 함께 정리합니다.</summary>
    private void OnDestroy()
    {
        foreach (var pool in _pools.Values) pool.Dispose();
        _pools.Clear();
        foreach (var item in _individuals)
        {
            if (item) RemoveIndividual(item);
        }
        _individuals.Clear();
        if (_staging) Destroy(_staging.gameObject);
    }

    #endregion
}
