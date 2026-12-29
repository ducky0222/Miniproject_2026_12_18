using System;

/// <summary>맵 변경 이벤트를 구독하여 인접면 탐색 결과를 갱신하고 표시 계층에 전달합니다.</summary>
internal sealed class AdjacentObjectObserver
{
    #region Constants and Fields

    // 같은 맵의 모든 갱신에서 계속 사용하는 슬롯입니다.
    private readonly AdjacentObjectScanner.Hit[] _hits = new AdjacentObjectScanner.Hit[AdjacentObjectScanner.SlotCount];
    // 구독한 맵과 마지막으로 탐색을 완료한 변경 번호입니다.
    private PlayableCubemap _map;
    private ulong _revision;

    #endregion

    #region Properties

    /// <summary>표시할 결과가 변경되면 호출합니다. 구독 직후에는 Hits를 직접 읽습니다.</summary>
    internal event Action Changed;

    /// <summary>상·우·하·좌 순으로 정렬된 20개 슬롯입니다. 회전 중이거나 미연결이면 비어 있습니다.</summary>
    internal ReadOnlySpan<AdjacentObjectScanner.Hit> Hits => _ready ? _hits : ReadOnlySpan<AdjacentObjectScanner.Hit>.Empty;

    // 대상이 없는 화면도 20개 슬롯을 갖는 유효한 결과입니다.
    private bool _ready;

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

    /// <summary>맵 비활성화 시 구독을 해제하고 마지막 화면을 숨깁니다.</summary>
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

    /// <summary>보드 알림과 동일한 확정 화면을 기준으로 탐색합니다.</summary>
    /// <param name="face">맵에 저장된 표시 면입니다.</param>
    /// <param name="orientation">맵에 저장된 화면 방향입니다.</param>
    private void HandleView(FaceType face, CubeOrientation orientation) => Refresh();

    /// <summary>회전 중에는 지난 화면의 결과를 읽지 못하도록 합니다.</summary>
    private void Invalidate()
    {
        if (!_ready) return;
        _ready = false;
        Changed?.Invoke();
    }

    /// <summary>같은 확정 동작에서 중복된 알림은 탐색 전에 걸러냅니다.</summary>
    private void Refresh()
    {
        if (!_map || (_ready && _revision == _map.AdjacentRevision)) return;
        if (!_map.TryScanAdjacent(_hits)) return;
        _revision = _map.AdjacentRevision;
        _ready = true;
        Changed?.Invoke();
    }

    #endregion
}
