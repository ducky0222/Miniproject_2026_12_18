using System;

/// <summary>보드 및 화면 변경을 확정한 뒤 인접면 관찰자에게 전달합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Events and Properties

    /// <summary>한 행동의 연쇄 반응이나 캐릭터의 한 칸 이동이 확정됐음을 알립니다.</summary>
    public event Action BoardChanged;

    /// <summary>연속된 회전의 첫 시작에만 기존 인접면을 숨기도록 알립니다.</summary>
    public event Action ViewTransitionStarted;

    /// <summary>미리보기를 포함해 실제로 표시되는 면과 방향이 확정되면 전달합니다.</summary>
    public event Action<FaceType, CubeOrientation> ViewChanged;

    /// <summary>이 맵에만 속하는 인접면 탐색 결과입니다.</summary>
    internal AdjacentObjectObserver AdjacentObjects { get; } = new();

    /// <summary>한 동작에서 보드와 화면 알림이 모두 발생해도 같은 변경 번호를 사용합니다.</summary>
    internal ulong AdjacentRevision { get; private set; }

    // 플레이어가 서 있는 면과 수동으로 확인하는 면이 다를 수 있습니다.
    private FaceType _displayFace;
    private CubeOrientation _displayOrientation;
    // 여러 면을 거치는 자동 복귀 중에는 중간 화면을 확정하지 않습니다.
    private bool _viewTransitioning;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>초기 배치 후 또는 맵 재활성화 시 최신 화면과 동기화합니다.</summary>
    private void OnEnable() => AdjacentObjects.Attach(this);

    /// <summary>비활성 맵은 탐색을 중단하고 표시 대상도 무효화합니다.</summary>
    private void OnDisable()
    {
        AdjacentObjects.Detach();
        CompleteInteraction();
    }

    #endregion

    #region Internal Methods

    /// <summary>인접면 칸에 표시할 원본 렌더러를 찾습니다. 이동 중인 NPC는 출발 칸에서 대여한 인스턴스를 유지합니다.</summary>
    /// <param name="hit">현재 관찰자가 확정한 한 줄의 탐색 결과입니다.</param>
    /// <returns>표시할 대상이 없거나 이미 반환된 경우 null입니다.</returns>
    internal UnityEngine.SpriteRenderer AdjacentSource(AdjacentObjectScanner.Hit hit)
    {
        if (hit.Kind == AdjacentObjectScanner.Target.None) return null;
        if (hit.Kind == AdjacentObjectScanner.Target.Player)
            return _player ? _player.GetComponent<UnityEngine.SpriteRenderer>() : null;

        int index = hit.Kind == AdjacentObjectScanner.Target.Npc && _run != null ? _npcStart : hit.Index;
        var item = _objects[index];
        return item ? item.Renderer : null;
    }

    /// <summary>회전 도중 같은 화면에서 시작 알림이 반복되지 않도록 합니다.</summary>
    internal void BeginViewTransition()
    {
        if (_viewTransitioning) return;
        _viewTransitioning = true;
        ViewTransitionStarted?.Invoke();
    }

    /// <summary>확정된 면을 먼저 저장해 어느 이벤트에서 조회해도 같은 결과를 받도록 합니다.</summary>
    /// <param name="face">회전이나 복귀가 끝난 뒤 보이는 면입니다.</param>
    /// <param name="orientation">해당 면의 화면 방향입니다.</param>
    /// <param name="boardChanged">점유물 또는 캐릭터의 위치까지 변경되었으면 참입니다.</param>
    internal void CommitView(FaceType face, CubeOrientation orientation, bool boardChanged = false)
    {
        bool changed = _viewTransitioning || face != _displayFace ||
            orientation.QuarterTurns != _displayOrientation.QuarterTurns;
        if (!changed && !boardChanged) return;

        _viewTransitioning = false;
        _displayFace = face;
        _displayOrientation = orientation;
        AdjacentRevision++;
        if (changed) ViewChanged?.Invoke(face, orientation);
        if (boardChanged) BoardChanged?.Invoke();
    }

    /// <summary>확정된 화면 기준으로 탐색하며 실행 중에는 실제 캐릭터 위치를 사용합니다.</summary>
    /// <param name="results">인접면 슬롯 20개를 담을 재사용 버퍼입니다.</param>
    /// <returns>초기화 전이거나 회전 중이면 탐색하지 않고 거짓을 반환합니다.</returns>
    internal bool TryScanAdjacent(Span<AdjacentObjectScanner.Hit> results)
    {
        if (_interaction == null || _viewTransitioning) return false;
        AdjacentObjectScanner.Scan(_interaction, _displayFace, _displayOrientation, results,
            _run == null ? _interaction.Player : _observerIndex, _run?.Position);
        return true;
    }

    #endregion

    #region Private Methods

    /// <summary>실제 플레이 화면과 보드가 모두 확정된 시점에 한 번 호출합니다.</summary>
    private void CommitBoard() => CommitView(CurrentFace, _orientation, boardChanged: true);

    #endregion
}
