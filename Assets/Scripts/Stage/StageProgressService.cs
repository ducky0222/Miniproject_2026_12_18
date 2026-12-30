using System;
using System.Collections.Generic;

/// <summary>한 플레이 기록의 입장 권한과 순차 해금을 원본 맵과 분리해 메모리에서 관리합니다.</summary>
public sealed class StageProgressService
{
    #region Constants and Fields

    // 다음 스테이지는 고정 ID의 숫자와 무관하게 이 목록에서 찾습니다.
    private readonly StageCatalog _catalog;
    // 미해금 항목은 등록하지 않으며 클리어 후에도 입장 권한을 유지합니다.
    private readonly Dictionary<string, StageProgressState> _states = new();

    #endregion

    #region Public Methods

    /// <summary>검증된 카탈로그의 첫 스테이지만 해금한 새 진행 기록을 만듭니다.</summary>
    /// <param name="catalog">진행 중 동일한 순서와 ID를 유지할 카탈로그입니다.</param>
    /// <exception cref="ArgumentException">목록 또는 스테이지 데이터가 유효하지 않을 때 발생합니다.</exception>
    public StageProgressService(StageCatalog catalog)
    {
        if (!catalog) throw new ArgumentNullException(nameof(catalog));
        if (!catalog.Validate(out var error)) throw new ArgumentException(error, nameof(catalog));
        _catalog = catalog;
        _states.Add(catalog.Stages[0].StageId, StageProgressState.Unlocked);
    }

    /// <summary>선택 화면에 표시할 진행 상태를 조회합니다.</summary>
    /// <param name="stageId">조회할 스테이지의 고정 ID입니다.</param>
    /// <returns>기록이 없거나 알 수 없는 ID는 잠금 상태입니다.</returns>
    public StageProgressState GetState(string stageId) =>
        stageId != null && _states.TryGetValue(stageId, out var state) ? state : StageProgressState.Locked;

    /// <summary>선택 목록 표시와 실제 입장에 같은 해금 조건을 적용합니다.</summary>
    /// <param name="stageId">입장을 요청한 스테이지의 고정 ID입니다.</param>
    /// <returns>해금했거나 클리어한 스테이지이면 true입니다.</returns>
    public bool CanEnter(string stageId) => GetState(stageId) != StageProgressState.Locked;

    /// <summary>원본 에셋 참조 없이 진행 기록을 카탈로그 순서로 복사합니다.</summary>
    /// <returns>다른 기록과 목록을 공유하지 않는 저장용 데이터입니다.</returns>
    internal StageProgressData Capture()
    {
        var data = new StageProgressData
        {
            version = StageProgressData.CurrentVersion,
            unlockedStageIds = new(),
            clearedStageIds = new()
        };
        foreach (var stage in _catalog.Stages)
        {
            if (CanEnter(stage.StageId)) data.unlockedStageIds.Add(stage.StageId);
            if (GetState(stage.StageId) == StageProgressState.Cleared) data.clearedStageIds.Add(stage.StageId);
        }
        return data;
    }

    /// <summary>전체 기록을 검증한 뒤 한 번에 반영해 실패 시 기존 진행도를 보존합니다.</summary>
    /// <param name="data">현재 버전의 저장 기록입니다.</param>
    /// <returns>중복이나 누락 없이 유효한 기록을 적용하면 true입니다.</returns>
    internal bool TryRestore(StageProgressData data)
    {
        if (data == null || data.version != StageProgressData.CurrentVersion ||
            data.unlockedStageIds == null || data.clearedStageIds == null) return false;

        var unlocked = new HashSet<string>(data.unlockedStageIds);
        var cleared = new HashSet<string>(data.clearedStageIds);
        if (unlocked.Count != data.unlockedStageIds.Count || cleared.Count != data.clearedStageIds.Count ||
            !cleared.IsSubsetOf(unlocked) || !unlocked.Contains(_catalog.Stages[0].StageId)) return false;
        // 순차 해금에서는 첫 미클리어 항목까지만 열려 있어야 합니다.
        int openCount = Math.Min(cleared.Count + 1, _catalog.Stages.Count);
        if (unlocked.Count != openCount) return false;
        for (int i = 0; i < openCount; i++)
        {
            string id = _catalog.Stages[i].StageId;
            if (!unlocked.Contains(id) || cleared.Contains(id) != (i < cleared.Count)) return false;
        }

        _states.Clear();
        foreach (string id in unlocked)
            _states[id] = cleared.Contains(id) ? StageProgressState.Cleared : StageProgressState.Unlocked;
        return true;
    }

    /// <summary>처음 성공한 스테이지를 기록하고 바로 다음 항목까지만 해금합니다.</summary>
    /// <param name="stageId">성공 판정을 받은 스테이지의 고정 ID입니다.</param>
    /// <returns>기록이 변경된 경우에만 true입니다. 재클리어와 잠긴 항목은 변경하지 않습니다.</returns>
    public bool TryClear(string stageId)
    {
        if (GetState(stageId) != StageProgressState.Unlocked) return false;
        _states[stageId] = StageProgressState.Cleared;
        var next = _catalog.GetNext(stageId);
        if (next) _states.TryAdd(next.StageId, StageProgressState.Unlocked);
        return true;
    }

    #endregion
}
