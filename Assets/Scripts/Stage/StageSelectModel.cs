using System;
using System.Collections.Generic;

/// <summary>해금된 스테이지만 추려 선택 화면의 목록 탐색과 초기 포커스를 계산합니다.</summary>
public sealed class StageSelectModel
{
    #region Constants and Fields

    // 원본 순서와 스테이지 목록을 제공하는 카탈로그입니다.
    private readonly StageCatalog _catalog;
    // 각 스테이지 ID의 해금·클리어 여부를 조회합니다.
    private readonly Func<string, StageProgressState> _stateResolver;
    // 미해금 스테이지를 제외한 선택 가능 목록입니다.
    private readonly List<StageData> _visibleStages = new();

    #endregion

    #region Public Properties

    /// <summary>선택 화면에 노출할 해금 및 클리어 스테이지 목록입니다.</summary>
    public IReadOnlyList<StageData> VisibleStages => _visibleStages;
    /// <summary>선택 화면에 표시되는 스테이지 수입니다.</summary>
    public int VisibleCount => _visibleStages.Count;
    /// <summary>현재 선택한 항목의 목록 인덱스이며 항목이 없으면 -1입니다.</summary>
    public int CurrentIndex { get; private set; } = -1;
    /// <summary>현재 선택 중인 스테이지 원본이며 항목이 없으면 null입니다.</summary>
    public StageData CurrentStage => CurrentIndex >= 0 && CurrentIndex < _visibleStages.Count
        ? _visibleStages[CurrentIndex]
        : null;
    /// <summary>현재 선택 중인 스테이지의 진행 상태이며 항목이 없으면 Locked입니다.</summary>
    public StageProgressState CurrentState => CurrentStage
        ? _stateResolver(CurrentStage.StageId)
        : StageProgressState.Locked;
    /// <summary>현재 선택 중인 스테이지가 이미 클리어되었으면 true입니다.</summary>
    public bool IsCurrentCleared => CurrentState == StageProgressState.Cleared;
    /// <summary>이전 스테이지로 이동할 수 있으면 true입니다.</summary>
    public bool CanMovePrevious => CurrentIndex > 0;
    /// <summary>다음 스테이지로 이동할 수 있으면 true입니다.</summary>
    public bool CanMoveNext => CurrentIndex >= 0 && CurrentIndex < _visibleStages.Count - 1;

    #endregion

    #region Constructors

    /// <summary>카탈로그와 진행 상태 조회기로 선택 모델을 초기화합니다.</summary>
    /// <param name="catalog">전체 스테이지 순서를 정의하는 카탈로그입니다.</param>
    /// <param name="stateResolver">스테이지 ID별 진행 상태를 반환하는 조회 함수입니다.</param>
    public StageSelectModel(StageCatalog catalog, Func<string, StageProgressState> stateResolver)
    {
        _catalog = catalog ? catalog : throw new ArgumentNullException(nameof(catalog));
        _stateResolver = stateResolver ?? throw new ArgumentNullException(nameof(stateResolver));
        Refresh();
    }

    #endregion

    #region Public Methods

    /// <summary>진행 상태를 다시 읽어 해금 목록을 갱신하고 기본 선택 위치를 정합니다.</summary>
    /// <param name="preferredStageId">유지하려는 스테이지 ID입니다. null이면 최신 미클리어 해금 스테이지를 선택합니다.</param>
    public void Refresh(string preferredStageId = null)
    {
        _visibleStages.Clear();
        var stages = _catalog.Stages;
        for (int i = 0; i < stages.Count; i++)
        {
            var stage = stages[i];
            if (!stage || string.IsNullOrEmpty(stage.StageId)) continue;
            var state = _stateResolver(stage.StageId);
            if (state is StageProgressState.Unlocked or StageProgressState.Cleared)
                _visibleStages.Add(stage);
        }

        if (_visibleStages.Count == 0)
        {
            CurrentIndex = -1;
            return;
        }

        if (!string.IsNullOrEmpty(preferredStageId) && SelectById(preferredStageId))
            return;

        CurrentIndex = FindDefaultIndex();
    }

    /// <summary>목록에서 이전 해금 스테이지로 한 칸 이동합니다.</summary>
    /// <returns>이동했으면 true이고 첫 항목이거나 목록이 비어 있으면 false입니다.</returns>
    public bool MovePrevious()
    {
        if (!CanMovePrevious) return false;
        CurrentIndex--;
        return true;
    }

    /// <summary>목록에서 다음 해금 스테이지로 한 칸 이동합니다.</summary>
    /// <returns>이동했으면 true이고 마지막 항목이거나 목록이 비어 있으면 false입니다.</returns>
    public bool MoveNext()
    {
        if (!CanMoveNext) return false;
        CurrentIndex++;
        return true;
    }

    /// <summary>지정한 ID의 스테이지가 해금 목록에 있으면 해당 항목을 선택합니다.</summary>
    /// <param name="stageId">선택할 스테이지의 고정 ID입니다.</param>
    /// <returns>표시 목록에서 찾아 선택했으면 true이고 없거나 미해금이면 false입니다.</returns>
    public bool SelectById(string stageId)
    {
        if (string.IsNullOrEmpty(stageId)) return false;
        for (int i = 0; i < _visibleStages.Count; i++)
        {
            if (_visibleStages[i].StageId != stageId) continue;
            CurrentIndex = i;
            return true;
        }
        return false;
    }

    #endregion

    #region Private Methods

    /// <summary>아직 클리어하지 않은 최신 해금 스테이지를 우선 선택하고, 모두 클리어했으면 마지막 항목을 선택합니다.</summary>
    /// <returns>초기 포커스로 사용할 표시 목록 인덱스입니다.</returns>
    private int FindDefaultIndex()
    {
        int latestUnlocked = -1;
        for (int i = 0; i < _visibleStages.Count; i++)
        {
            if (_stateResolver(_visibleStages[i].StageId) == StageProgressState.Unlocked)
                latestUnlocked = i;
        }
        return latestUnlocked >= 0 ? latestUnlocked : _visibleStages.Count - 1;
    }

    #endregion
}
