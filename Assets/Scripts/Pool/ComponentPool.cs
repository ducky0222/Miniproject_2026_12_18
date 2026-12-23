using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

/// <summary>한 Prefab의 컴포넌트를 메인 스레드에서 대여하고 명시적으로 반환받습니다.</summary>
/// <typeparam name="T">Prefab 루트의 컴포넌트입니다. IPoolable을 구현하면 수명 콜백을 받습니다.</typeparam>
public sealed class ComponentPool<T> : IDisposable where T : Component
{
    #region Constants and Fields

    // 새 인스턴스를 복제할 원본입니다.
    private readonly T _prefab;
    // 대여 전 활성화를 막는 비활성 부모입니다.
    private readonly Transform _storage;
    // 반환된 인스턴스의 보관과 재대여를 담당합니다.
    private readonly ObjectPool<T> _pool;
    // 중복 반환을 막기 위해 현재 대여 중인 인스턴스를 추적합니다.
    private readonly HashSet<T> _rented = new();
    // 반환 후 보관 가능한 수량과 사전 생성 수량의 상한입니다.
    private readonly int _maxSize;
    // 재대여 시 복원할 기본 회전값입니다.
    private readonly Quaternion _rotation;
    // 재대여 시 복원할 기본 크기입니다.
    private readonly Vector3 _scale;
    // 대여 및 반환 콜백에서 같은 풀로 재진입하는 것을 막습니다.
    private bool _busy;
    // 종료한 풀의 재사용을 차단합니다.
    private bool _disposed;

    #endregion

    #region Public Properties

    /// <summary>비활성 면에 배치된 인스턴스를 포함한 현재 대여 수입니다.</summary>
    public int CountActive => _rented.Count;

    /// <summary>다음 대여에 사용할 수 있는 보관 수입니다.</summary>
    public int CountInactive => _pool.CountInactive;

    /// <summary>대여 중이거나 보관 중인 전체 수입니다.</summary>
    public int CountAll => CountActive + CountInactive;

    #endregion

    #region Public Methods

    /// <summary>활성 Prefab도 대여 전까지 OnEnable이 실행되지 않도록 비활성 보관소를 만듭니다.</summary>
    /// <param name="prefab">복제할 원본 컴포넌트입니다.</param>
    /// <param name="poolRoot">보관소의 부모입니다. 생략하면 Scene 루트에 생성합니다.</param>
    /// <param name="maxSize">반환 후 보관할 최대 개수입니다. 동시 대여 수는 제한하지 않습니다.</param>
    public ComponentPool(T prefab, Transform poolRoot = null, int maxSize = 30)
    {
        if (!prefab) throw new ArgumentNullException(nameof(prefab));
        if (maxSize < 1) throw new ArgumentOutOfRangeException(nameof(maxSize));

        _prefab = prefab;
        _maxSize = maxSize;
        _rotation = prefab.transform.localRotation;
        _scale = prefab.transform.localScale;
        var storage = new GameObject($"{prefab.name} Pool");
        storage.SetActive(false);
        _storage = storage.transform;
        _storage.SetParent(poolRoot, false);
        _pool = new ObjectPool<T>(CreateInstance, actionOnDestroy: DestroyInstance,
            collectionCheck: false, defaultCapacity: Math.Min(10, maxSize), maxSize: maxSize);
    }

    /// <summary>배치와 초기화를 마친 인스턴스를 활성화해 반환합니다.</summary>
    /// <param name="parent">대여 중 사용할 부모입니다. null이면 Scene 루트에 둡니다.</param>
    /// <param name="localPosition">부모 기준 위치입니다.</param>
    /// <param name="configure">OnRent 전에 데이터를 설정할 선택적 콜백입니다.</param>
    /// <returns>초기화와 활성화 요청을 마친 대여 인스턴스입니다.</returns>
    public T Get(Transform parent = null, Vector3 localPosition = default, Action<T> configure = null)
    {
        CheckAvailable();
        _busy = true;
        T item = null;
        var rentStarted = false;
        try
        {
            item = _pool.Get();
            var target = item.transform;
            target.SetParent(parent, false);
            target.SetLocalPositionAndRotation(localPosition, _rotation);
            target.localScale = _scale;
            _rented.Add(item);
            configure?.Invoke(item);
            if (item is IPoolable poolable)
            {
                rentStarted = true;
                poolable.OnRent();
            }
            item.gameObject.SetActive(true);
            return item;
        }
        catch
        {
            if (ReferenceEquals(item, null)) throw;
            _rented.Remove(item);
            if (rentStarted) Retire(item);
            else DestroyInstance(item);
            throw;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>이 풀에서 대여한 인스턴스만 반환받고 보관 한도를 넘으면 제거합니다.</summary>
    /// <param name="item">Get에서 반환한 컴포넌트입니다.</param>
    public void Release(T item)
    {
        CheckAvailable();
        if (!item) throw new ArgumentNullException(nameof(item));
        if (!_rented.Remove(item))
            throw new InvalidOperationException("이미 반환했거나 다른 풀에서 대여한 인스턴스입니다.");

        _busy = true;
        try
        {
            if (item is IPoolable poolable) poolable.OnReturn();
            item.gameObject.SetActive(false);
            item.transform.SetParent(_storage, false);
            _pool.Release(item);
        }
        catch
        {
            DestroyInstance(item);
            throw;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>대여 콜백 없이 지정한 수까지 비활성 인스턴스를 미리 준비합니다.</summary>
    /// <param name="count">목표 보관 수입니다. 최대 보관 수를 넘길 수 없습니다.</param>
    public void Prewarm(int count)
    {
        CheckAvailable();
        if (count < 0 || count > _maxSize) throw new ArgumentOutOfRangeException(nameof(count));
        if (CountInactive >= count) return;

        using var handle = ListPool<T>.Get(out var buffer);
        try
        {
            for (var i = 0; i < count; i++) buffer.Add(_pool.Get());
        }
        finally
        {
            foreach (var item in buffer) _pool.Release(item);
        }
    }

    /// <summary>보관 중인 인스턴스만 제거합니다. 대여 중인 인스턴스는 계속 사용할 수 있습니다.</summary>
    public void Clear()
    {
        CheckAvailable();
        _pool.Clear();
    }

    /// <summary>대여 중인 인스턴스도 회수해 제거하고 보관소와 풀을 종료합니다.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_busy) throw new InvalidOperationException("콜백에서 같은 풀을 종료할 수 없습니다.");
        _disposed = true;
        foreach (var item in _rented) Retire(item);
        _rented.Clear();
        _pool.Dispose();
        if (_storage) Object.Destroy(_storage.gameObject);
    }

    #endregion

    #region Private Methods

    /// <summary>대여 실패나 풀 종료 시 정리 콜백이 실패해도 인스턴스를 폐기합니다.</summary>
    /// <param name="item">재사용하지 않을 대여 인스턴스입니다.</param>
    private static void Retire(T item)
    {
        if (!item) return;
        try
        {
            if (item is IPoolable poolable) poolable.OnReturn();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, item);
        }
        DestroyInstance(item);
    }

    /// <summary>종료 후 사용과 수명 콜백에서 같은 풀을 재호출하는 동작을 차단합니다.</summary>
    private void CheckAvailable()
    {
        if (_disposed || !_storage) throw new ObjectDisposedException(nameof(ComponentPool<T>));
        if (_busy) throw new InvalidOperationException("콜백에서 같은 풀을 다시 호출할 수 없습니다.");
    }

    /// <summary>비활성 보관소 아래에 복제하여 부모 변경 중에도 활성화를 방지합니다.</summary>
    /// <returns>비활성 보관소에 생성한 컴포넌트입니다.</returns>
    private T CreateInstance()
    {
        var item = Object.Instantiate(_prefab, _storage, false);
        item.gameObject.SetActive(false);
        return item;
    }

    /// <summary>보관하지 않을 인스턴스를 즉시 비활성화하고 프레임 종료 시 제거합니다.</summary>
    /// <param name="item">제거할 컴포넌트입니다.</param>
    private static void DestroyInstance(T item)
    {
        if (!item) return;
        item.gameObject.SetActive(false);
        Object.Destroy(item.gameObject);
    }

    #endregion
}
