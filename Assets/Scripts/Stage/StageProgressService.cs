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
