using System;
using Utilities;

/// <summary>인게임 씬의 진행 단계를 소유합니다. 맵 작업과 화면 갱신은 각각 실행부와 이벤트 구독자가 담당합니다.</summary>
public sealed class GameStateManager : SingletonMonoBehaviour<GameStateManager>
{
    #region Constants and Fields

    // 모든 구독자가 같은 전환 결과를 확인할 때까지 추가 요청을 막습니다.
    private bool _notifying;

    /// <summary>전환을 전달하는 동안 맵이 다음 요청의 부수 효과를 먼저 적용하지 않도록 합니다.</summary>
    internal bool IsNotifying => _notifying;

    #endregion

    #region Public Properties

    /// <summary>맵 준비 완료 통지 전까지는 초기화 단계입니다.</summary>
    public GameState CurrentState { get; private set; } = GameState.Initializing;

    /// <summary>마지막 실제 전환 직전 단계입니다. 최초 전환 전에는 초기화 단계입니다.</summary>
    public GameState PreviousState { get; private set; } = GameState.Initializing;

    /// <summary>상태가 확정된 후 이전 단계와 새 단계를 순서대로 한 번 전달합니다.</summary>
    public event Action<GameState, GameState> StateChanged;

    #endregion

    #region Public Methods

    /// <summary>현재 진행 단계에서 요청할 수 있는 기능인지 조회합니다.</summary>
    /// <param name="action">검사할 조작이나 전환 사유입니다.</param>
    /// <param name="conditionMet">시작 준비 또는 조건부 메뉴 접근 조건의 검사 결과입니다.</param>
    /// <returns>단계별 권한이 있으면 참입니다.</returns>
    public bool Can(GameAction action, bool conditionMet = false) =>
        GameStateRules.Can(CurrentState, action, conditionMet);

    /// <summary>맵 작업을 직접 실행하지 않고 진행 단계만 확정합니다. 이벤트 처리 중에는 다시 전환할 수 없습니다.</summary>
    /// <param name="action">단계 전환을 일으키는 요청이나 작업 완료 사유입니다.</param>
    /// <param name="conditionMet">NPC 출발 조건을 확인했을 때 참을 전달합니다.</param>
    /// <returns>허용된 요청이면 참입니다. 배치 중 초기화는 상태 변경 알림 없이 성공합니다.</returns>
    public bool TryTransition(GameAction action, bool conditionMet = false)
    {
        if (_notifying) return false;
        var next = GameStateRules.Destination(CurrentState, action, conditionMet);
        if (!next.HasValue) return false;
        if (next.Value == CurrentState) return true;

        PreviousState = CurrentState;
        CurrentState = next.Value;
        _notifying = true;
        try
        {
            StateChanged?.Invoke(PreviousState, CurrentState);
        }
        finally
        {
            _notifying = false;
        }
        return true;
    }

    #endregion
}
