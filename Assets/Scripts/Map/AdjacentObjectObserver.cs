using System;

/// <summary>맵 변경 이벤트를 구독하여 화면 바깥 Goal과 NPC 마커 상태를 갱신하고 표시 계층에 전달합니다.</summary>
internal sealed class AdjacentObjectObserver
{
    #region Constants and Fields

    // 최신 확정 화면에서 계산한 Goal과 NPC 마커 상태입니다.
    private AdjacentObjectScanner.Snapshot _snapshot;
    // 구독한 맵과 마지막으로 탐색을 완료한 변경 번호입니다.
    private PlayableCubemap _map;
    private ulong _revision;
    // 회전 중이거나 미연결 상태에서는 표시를 숨깁니다.
    private bool _ready;

    #endregion

    #region Properties

    /// <summary>표시할 마커 결과가 변경되면 호출합니다. 구독 직후에는 Current를 직접 읽습니다.</summary>
    internal event Action Changed;

    /// <summary>현재 화면에 마커를 표시할 유효한 스냅샷이 있으면 true입니다.</summary>
    internal bool HasSnapshot => _ready;

    /// <summary>최신 Goal과 NPC 마커 스냅샷입니다. 회전 중이거나 미연결이면 기본값입니다.</summary>
    internal AdjacentObjectScanner.Snapshot Current => _ready ? _snapshot : default;

    #endregion

    #region Internal Methods

    /// <summary>중복 구독 없이 현재 맵을 연결하고 이미 확정된 배치도 즉시 읽습니다.</summary>
    /// <param name="map">관찰할 맵입니다.</param>
    internal void Attach(PlayableCubemap map)
    {
        if (ReferenceEquals(_map, map)) return;
        Detach();
        _map = map;
        _map.BoardChanged += Refresh;
        _map.ViewChanged += HandleView;
        _map.ViewTransitionStarted += Invalidate;
        Refresh();
    }

    /// <summary>맵 비활성화 시 구독을 해제하고 마지막 화면의 마커를 숨깁니다.</summary>
    internal void Detach()
    {
        if (ReferenceEquals(_map, null)) return;
        _map.BoardChanged -= Refresh;
        _map.ViewChanged -= HandleView;
        _map.ViewTransitionStarted -= Invalidate;
        _map = null;
        Invalidate();
    }

    #endregion

    #region Private Methods

    /// <summary>보드 알림과 동일한 확정 화면을 기준으로 마커를 갱신합니다.</summary>
    /// <param name="face">맵에 저장된 표시 면입니다.</param>
    /// <param name="orientation">맵에 저장된 화면 방향입니다.</param>
    private void HandleView(FaceType face, CubeOrientation orientation) => Refresh();

    /// <summary>회전 중에는 이전 화면의 마커가 남지 않도록 숨깁니다.</summary>
    private void Invalidate()
    {
        if (!_ready) return;
        _ready = false;
        _snapshot = default;
        Changed?.Invoke();
    }

    /// <summary>같은 확정 동작에서 중복된 알림은 탐색 전에 걸러냅니다.</summary>
    private void Refresh()
    {
        if (!_map || (_ready && _revision == _map.AdjacentRevision)) return;
        if (!_map.TryScanAdjacent(out var next)) return;
        _snapshot = next;
        _revision = _map.AdjacentRevision;
        _ready = true;
        Changed?.Invoke();
    }

    #endregion
}
