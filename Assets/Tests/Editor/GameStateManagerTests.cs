using NUnit.Framework;
using UnityEngine;
using static GameState;
using static GameAction;

/// <summary>실제 맵이나 UI 없이 진행 단계와 이벤트 계약을 검증합니다.</summary>
public sealed class GameStateManagerTests
{
    // 매 테스트마다 별도 오브젝트에서 상태를 확인합니다.
    private GameStateManager _manager;

    #region Public Methods

    /// <summary>현재 씬의 매니저를 건드리지 않고 테스트 대상을 만듭니다.</summary>
    [SetUp]
    public void SetUp()
    {
        _manager = new GameObject("상태 전환 테스트").AddComponent<GameStateManager>();
    }

    /// <summary>검증에 사용한 임시 오브젝트만 정리합니다.</summary>
    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_manager.gameObject);

    /// <summary>초기화, 배치 정지, 관찰과 재시작을 순서대로 검증합니다.</summary>
    [Test]
    public void PauseAndResumeReturnToTheirOwnPhase()
    {
        Assert.AreEqual(Initializing, _manager.CurrentState);
        Step(Ready, Placement);
        Step(Pause, PlacementPaused);
        Step(Resume, Placement);
        Assert.IsFalse(_manager.TryTransition(StartNpc));
        Step(StartNpc, NpcRunning);
        Step(Pause, Observing);
        Step(Resume, NpcRunning);
        Step(Restart, Placement);
    }

    /// <summary>실패 복구와 성공 후 다시하기가 서로의 전환을 허용하지 않는지 확인합니다.</summary>
    [Test]
    public void OutcomesRequireTheirOwnRecovery()
    {
        Step(Ready, Placement);
        Step(StartNpc, NpcRunning);
        Step(Fail, Failure);
        Assert.IsFalse(_manager.TryTransition(Retry));
        Step(Recovered, Placement);
        Step(StartNpc, NpcRunning);
        Step(Clear, Cleared);
        Assert.IsFalse(_manager.TryTransition(Recovered));
        Step(Retry, Placement);
    }

    /// <summary>중복 요청과 이벤트 처리 중 재진입이 이전 상태를 덮어쓰지 않는지 확인합니다.</summary>
    [Test]
    public void RejectedRequestsDoNotNotifyOrMutate()
    {
        int calls = 0;
        _manager.StateChanged += (before, after) =>
        {
            calls++;
            Assert.AreEqual(Initializing, before);
            Assert.AreEqual(Placement, after);
            Assert.AreEqual(after, _manager.CurrentState);
            Assert.IsFalse(_manager.TryTransition(Pause));
        };
        Assert.IsFalse(_manager.TryTransition(StartNpc, true));
        Step(Ready, Placement);
        Assert.IsFalse(_manager.TryTransition(Ready));
        Assert.IsFalse(_manager.TryTransition(Restart));
        Assert.IsFalse(_manager.TryTransition((GameAction)999, true));
        Assert.IsTrue(_manager.TryTransition(ResetStage));
        Assert.AreEqual(Initializing, _manager.PreviousState);
        Assert.AreEqual(Placement, _manager.CurrentState);
        Assert.AreEqual(1, calls);
    }

    /// <summary>기획서의 네 단계별 권한을 조건 충족 전후로 대조합니다.</summary>
    [Test]
    public void PermissionsMatchStageRules()
    {
        var actions = new[] { MovePlayer, Manipulate, Undo, MoveNpc, StartNpc, Pause, Resume,
            Rotate, Restart, ResetStage, Hint, Settings };
        var rows = new[] { "1110?101011?", "0000001001?1", "00010101111?", "100000111111" };
        var states = new[] { Placement, PlacementPaused, NpcRunning, Observing };
        for (int i = 0; i < states.Length; i++)
        for (int j = 0; j < actions.Length; j++)
        {
            string label = $"{states[i]} / {actions[j]}";
            Assert.AreEqual(rows[i][j] == '1', GameStateRules.Can(states[i], actions[j]), label);
            Assert.AreEqual(rows[i][j] != '0', GameStateRules.Can(states[i], actions[j], true), label);
        }
    }

    #endregion

    #region Private Methods

    /// <summary>외부 조건을 만족한 요청이 예상 단계에 도달하는지 확인합니다.</summary>
    /// <param name="action">시험할 진행 요청입니다.</param>
    /// <param name="expected">요청 직후 기대하는 단계입니다.</param>
    private void Step(GameAction action, GameState expected)
    {
        var previous = _manager.CurrentState;
        Assert.IsTrue(_manager.TryTransition(action, true), action.ToString());
        Assert.AreEqual(previous, _manager.PreviousState);
        Assert.AreEqual(expected, _manager.CurrentState);
    }

    #endregion
}
