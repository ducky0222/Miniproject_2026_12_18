using System;
using UnityEngine;

/// <summary>정식 입장한 맵의 성공 이벤트를 진행 기록에 연결합니다.</summary>
[DisallowMultipleComponent]
public sealed class PlaySceneController : MonoBehaviour
{
    #region Constants and Fields

    // 성공 판정과 실제 맵 원본을 확인할 대상입니다.
    private PlayableCubemap _map;
    // 입장을 확정한 매니저만 사용합니다.
    private StageProgressManager _progress;
    // 테스트용 맵 교체와 다른 입장의 성공을 구분합니다.
    private StageData _enteredStage;

    #endregion

    #region Public Properties

    /// <summary>현재 씬에서 정식 입장이 확정된 스테이지 원본이며 유효하지 않으면 null입니다.</summary>
    public StageData CurrentStage => IsCurrentEntry() ? _enteredStage : null;
    /// <summary>성공 후 저장까지 완료되어 다음 스테이지로 이동할 수 있으면 true입니다.</summary>
    public bool HasNextStage => GetNextStage() != null;
    /// <summary>현재 확정 입장한 스테이지를 최초 배치로 다시 시작할 수 있으면 true입니다.</summary>
    public bool CanRestartStage => IsCurrentEntry() && _map.CanLoadBoard;
    /// <summary>저장 실패로 재시도가 필요한 상태인지 나타냅니다.</summary>
    public bool HasUnsavedChanges => _progress && _progress.HasUnsavedChanges;
    /// <summary>마지막 저장 또는 진행 오류 메시지이며 정상이면 null입니다.</summary>
    public string LastError => _progress ? _progress.LastError : null;
    /// <summary>저장을 완료했거나 이미 저장된 스테이지를 재클리어했을 때 결과창에 알립니다.</summary>
    public event Action<StageData> ClearCompleted;
    /// <summary>저장에 실패했을 때 재시도 안내에 쓸 오류를 전달합니다.</summary>
    public event Action<string> SaveFailed;

    #endregion

    #region Public Methods

    /// <summary>선택 화면을 거친 첫 입장이 확정된 맵에만 진행 기록을 연결합니다.</summary>
    internal static void EnterInitialStage(PlayableCubemap map, StageProgressManager progress)
    {
        if (!TryEnterSelectedStage(map, progress, current: null)) return;
        if (!map.TryGetComponent<PlaySceneController>(out var controller))
            controller = map.gameObject.AddComponent<PlaySceneController>();
        controller.Bind(map, progress);
    }

    /// <summary>정상적으로 입장을 확정한 직후 해당 맵의 성공 이벤트에 연결합니다.</summary>
    /// <param name="map">실제 배치를 완료한 맵입니다.</param>
    /// <param name="progress">해당 입장을 확정한 진행 관리자입니다.</param>
    internal void Bind(PlayableCubemap map, StageProgressManager progress)
    {
        if (_map) _map.StageCleared -= HandleClear;
        _map = map;
        _progress = progress;
        _enteredStage = progress.CurrentStage;
        if (isActiveAndEnabled) _map.StageCleared += HandleClear;
    }

    /// <summary>클리어와 저장을 모두 마친 뒤 입장 가능한 다음 스테이지를 조회합니다.</summary>
    /// <returns>다음 스테이지 원본이며 마지막 스테이지이거나 미저장·미클리어 상태면 null입니다.</returns>
    public StageData GetNextStage()
    {
        if (!IsCurrentEntry() || !_map.Manager || _map.Manager.CurrentState != GameState.Cleared) return null;
        return _progress.GetNextStage();
    }

    /// <summary>같은 PlayScene에서 다음 스테이지의 선택, 소비, 로드와 입장 확정을 한 번에 처리합니다.</summary>
    /// <returns>다음 스테이지 배치와 입장 확정을 완료하면 true이고 실패하면 false입니다.</returns>
    public bool TryLoadNextStage()
    {
        var next = GetNextStage();
        if (!next || !_map.CanLoadBoard) return false;
        if (!_progress.TrySelectStage(next.StageId)) return false;
        if (!TryEnterSelectedStage(_map, _progress, this)) return false;
        _enteredStage = _progress.CurrentStage;
        return true;
    }

    /// <summary>진행 기록을 유지한 채 현재 확정 입장한 스테이지를 최초 배치로 다시 시작합니다.</summary>
    /// <returns>현재 스테이지의 배치를 복원하면 true입니다.</returns>
    public bool TryRestartStage()
    {
        if (!CanRestartStage) return false;
        return _map.LoadStage(_enteredStage, playNpcRestart: false);
    }

    /// <summary>선택 화면으로 복귀하기 전에 현재 씬의 입장 상태를 안전하게 정리합니다.</summary>
    /// <returns>미저장 변경 없이 입장을 정리했으면 true이고 미저장 기록이 있으면 false입니다.</returns>
    public bool TryPrepareLeave()
    {
        if (!_progress) return true;
        if (_progress.HasUnsavedChanges) return false;
        if (_progress.CurrentStage == _enteredStage) _progress.LeaveStage();
        _enteredStage = null;
        return true;
    }

    /// <summary>저장 실패 안내에서 같은 기록을 다시 저장합니다.</summary>
    /// <returns>미저장 기록을 저장하고 완료를 알렸을 때만 true입니다.</returns>
    public bool RetrySave()
    {
        if (!IsCurrentEntry() || !_progress.HasUnsavedChanges) return false;
        return NotifyResult(_progress.RetrySave());
    }

    #endregion

    #region Private Methods

    /// <summary>선택을 한 번 소비하고 실제 배치한 원본이 요청과 일치할 때만 입장을 확정합니다.</summary>
    /// <param name="map">배치를 적용할 플레이 맵입니다.</param>
    /// <param name="progress">선택 요청과 확정된 입장을 관리합니다.</param>
    /// <param name="current">다음 스테이지로 이동할 때 복구할 기존 입장입니다. 첫 입장에서는 null입니다.</param>
    private static bool TryEnterSelectedStage(PlayableCubemap map, StageProgressManager progress,
        PlaySceneController current)
    {
        bool initial = current == null;
        if (!progress || !progress.TryConsumeSelectedStage(out var target))
        {
            if (initial) Debug.LogError("유효한 스테이지 선택 요청이 없어 입장을 중단했습니다.", map);
            return false;
        }

        var previous = initial ? null : current._enteredStage;
        bool confirmed = false;
        try
        {
            confirmed = map.LoadStage(target, playNpcRestart: true) && progress.TryConfirmEntry(map.CurrentStage);
            if (confirmed) return true;
            if (initial) Debug.LogError("선택한 스테이지의 초기 배치를 확정하지 못했습니다.", map);
            else Debug.LogError("다음 스테이지 배치를 확정하지 못했습니다.", current);
            return false;
        }
        finally
        {
            if (!confirmed)
            {
                if (initial) progress.LeaveStage();
                else
                {
                    // 배치가 바뀐 뒤에는 직전 스테이지의 저장 권한을 되살리지 않습니다.
                    bool preserved = map && map.CurrentStage == previous;
                    progress.CancelLoading(restorePrevious: preserved);
                    if (!preserved) current._enteredStage = null;
                }
            }
        }
    }

    /// <summary>실제 배치가 정식 입장 시점의 원본과 일치하는지 확인합니다.</summary>
    /// <returns>맵과 매니저 양쪽의 원본이 동일하면 true입니다.</returns>
    private bool IsCurrentEntry() => _map && _progress && _enteredStage &&
        _map.CurrentStage == _enteredStage && _progress.CurrentStage == _enteredStage;

    /// <summary>게임 상태 전환까지 성공한 경우에만 해금과 저장을 요청합니다.</summary>
    private void HandleClear()
    {
        if (!IsCurrentEntry() || !_map.Manager || _map.Manager.CurrentState != GameState.Cleared) return;
        NotifyResult(_progress.TryClearCurrentStage(_enteredStage));
    }

    /// <summary>저장 처리 이후에만 후속 화면에 결과를 알립니다.</summary>
    /// <param name="saved">진행 기록이 디스크와 일치하는지 나타냅니다.</param>
    /// <returns>저장 처리 성공 여부입니다.</returns>
    private bool NotifyResult(bool saved)
    {
        if (saved) ClearCompleted?.Invoke(_enteredStage);
        else
        {
            Debug.LogWarning(_progress.LastError, this);
            SaveFailed?.Invoke(_progress.LastError);
        }
        return saved;
    }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>재활성화하면 기존 맵의 이벤트를 다시 구독합니다.</summary>
    private void OnEnable()
    {
        if (_map) _map.StageCleared += HandleClear;
    }

    /// <summary>씬 이탈 또는 비활성화 시 중복 구독을 방지합니다.</summary>
    private void OnDisable()
    {
        if (_map) _map.StageCleared -= HandleClear;
    }

    /// <summary>이 씬의 입장만 정리하고 다음 씬에 전달할 선택은 보존합니다.</summary>
    private void OnDestroy()
    {
        if (_progress && _progress.CurrentStage == _enteredStage && _progress.SelectedStageId == null)
            _progress.LeaveStage();
    }

    #endregion
}
