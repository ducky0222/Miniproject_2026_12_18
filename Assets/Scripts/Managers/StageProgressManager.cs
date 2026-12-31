using System;
using System.IO;
using UnityEngine;
using Utilities;

/// <summary>씬 사이에 진행 기록과 입장 요청을 유지하며 실제 입장이 확인된 맵만 저장합니다.</summary>
public sealed class StageProgressManager : SingletonDontDestroy<StageProgressManager>
{
    #region Constants and Fields

    // 씬 오브젝트 대신 빌드용 원본 목록을 보관합니다.
    [Tooltip("게임 시작 시 사용할 StageCatalog 에셋을 연결하세요.")]
    [SerializeField] private StageCatalog _stageCatalog;
    // 정상적으로 불러온 진행 기록만 공개합니다.
    private StageProgressService _progress;
    // 최초 로드와 이후 저장에 같은 저장소를 사용합니다.
    private ISaveRepository _repository;
    // 요청을 소비한 뒤 실제 맵 생성이 끝날 때까지 보관할 원본입니다.
    private StageData _loadingStage;
    // 같은 씬 전환 도중 로드에 실패했을 때만 복구할 직전 입장 원본입니다.
    private StageData _previousStage;

    #endregion

    #region Public Properties

    /// <summary>선택 화면에서 조회할 원본 목록입니다.</summary>
    public StageCatalog Catalog => _stageCatalog;
    /// <summary>입장과 진행 처리가 가능한 상태인지 나타냅니다.</summary>
    public bool IsInitialized => _progress != null;
    /// <summary>아직 소비하지 않은 입장 요청이며 없으면 null입니다.</summary>
    public string SelectedStageId { get; private set; }
    /// <summary>맵 생성 성공을 확인한 원본이며 이탈하거나 로드 중이면 null입니다.</summary>
    public StageData CurrentStage { get; private set; }
    /// <summary>현재 스테이지의 고정 ID이며 입장 전에는 null입니다.</summary>
    public string CurrentStageId => CurrentStage ? CurrentStage.StageId : null;
    /// <summary>저장 실패로 재시도가 필요하면 true입니다.</summary>
    public bool HasUnsavedChanges { get; private set; }
    /// <summary>마지막 초기화 또는 저장 오류이며 성공하면 null입니다.</summary>
    public string LastError { get; private set; }

    #endregion

    #region Singleton Methods

    /// <summary>첫 인스턴스에서만 로컬 기록을 준비합니다.</summary>
    protected override void OnAwake()
    {
        if (!IsInitialized && !TryInitialize(_stageCatalog, new JsonSaveRepository()))
            Debug.LogError(LastError, this);
    }

    #endregion

    #region Public Methods

    /// <summary>초기화 실패 후 재시도하거나 활성화 전에 별도 저장소를 지정합니다.</summary>
    /// <param name="catalog">진행 순서와 원본을 제공하는 목록입니다.</param>
    /// <param name="repository">이번 실행에서 사용할 저장소입니다.</param>
    /// <returns>새 기록을 준비하면 true이며 이미 초기화된 기록은 교체하지 않습니다.</returns>
    public bool TryInitialize(StageCatalog catalog, ISaveRepository repository)
    {
        if (IsInitialized) return false;
        if (!catalog || repository == null)
        {
            LastError = "스테이지 목록과 저장소가 필요합니다.";
            return false;
        }
        try
        {
            var progress = repository.Load(catalog);
            if (progress == null) throw new InvalidDataException("진행 기록이 없습니다.");
            _stageCatalog = catalog;
            _repository = repository;
            _progress = progress;
            LastError = null;
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            LastError = $"진행 기록을 불러오지 못했습니다. {error.Message}";
            return false;
        }
    }

    /// <summary>선택 화면에서 표시할 상태를 조회합니다.</summary>
    /// <param name="stageId">원본의 고정 ID입니다.</param>
    /// <returns>초기화 전과 미등록 ID는 잠금 상태입니다.</returns>
    public StageProgressState GetStageState(string stageId) =>
        _progress?.GetState(stageId) ?? StageProgressState.Locked;

    /// <summary>현재 기록에서 입장이 허용되는지 확인합니다.</summary>
    /// <param name="stageId">요청할 스테이지 ID입니다.</param>
    /// <returns>해금 또는 클리어한 경우 true입니다.</returns>
    public bool CanEnterStage(string stageId) => _progress?.CanEnter(stageId) == true;

    /// <summary>씬 이동 전에 유효한 입장 요청 하나만 예약합니다.</summary>
    /// <param name="stageId">선택한 스테이지의 ID입니다.</param>
    /// <returns>로딩 중이거나 미저장 기록이 있거나 잠긴 경우 false입니다.</returns>
    public bool TrySelectStage(string stageId)
    {
        if (_loadingStage || HasUnsavedChanges) return false;
        SelectedStageId = CanEnterStage(stageId) ? stageId : null;
        return SelectedStageId != null;
    }

    /// <summary>최초 맵 생성 직전에 요청을 한 번만 가져옵니다.</summary>
    /// <param name="stage">로드할 원본이며 실패하면 null입니다.</param>
    /// <returns>입장 권한과 원본을 다시 확인하면 true입니다.</returns>
    public bool TryConsumeSelectedStage(out StageData stage)
    {
        string id = SelectedStageId;
        SelectedStageId = null;
        stage = !HasUnsavedChanges && CanEnterStage(id) ? Catalog.Find(id) : null;
        if (!stage) return false;
        _previousStage = CurrentStage;
        CurrentStage = null;
        _loadingStage = stage;
        return true;
    }

    /// <summary>맵 생성 성공 후 요청과 실제 맵이 일치할 때만 입장을 확정합니다.</summary>
    /// <param name="stage">실제 로드된 맵의 원본입니다.</param>
    /// <returns>입장 확정에 성공하면 true입니다.</returns>
    public bool TryConfirmEntry(StageData stage)
    {
        if (!stage || stage != _loadingStage) return false;
        CurrentStage = stage;
        _loadingStage = null;
        _previousStage = null;
        return true;
    }

    /// <summary>로드 실패 시 대기 중인 요청을 정리하고 필요하면 직전 입장을 복구합니다.</summary>
    /// <param name="restorePrevious">맵이 직전 스테이지를 그대로 유지한 경우에만 true로 전달합니다.</param>
    internal void CancelLoading(bool restorePrevious = false)
    {
        SelectedStageId = null;
        if (!_loadingStage) return;
        _loadingStage = null;
        CurrentStage = restorePrevious ? _previousStage : null;
        _previousStage = null;
    }

    /// <summary>선택 화면 복귀 또는 로드 취소 시 입장 정보만 비웁니다.</summary>
    public void LeaveStage()
    {
        SelectedStageId = null;
        _loadingStage = null;
        _previousStage = null;
        CurrentStage = null;
    }

    /// <summary>입장한 맵의 성공을 반영하고 최초 클리어 기록을 즉시 저장합니다.</summary>
    /// <param name="stage">클리어 이벤트를 발생시킨 맵의 원본입니다.</param>
    /// <returns>재클리어를 포함해 기록이 저장된 상태이면 true입니다.</returns>
    public bool TryClearCurrentStage(StageData stage)
    {
        if (!stage || stage != CurrentStage) return false;
        if (_progress.TryClear(CurrentStageId)) HasUnsavedChanges = true;
        return !HasUnsavedChanges || RetrySave();
    }

    /// <summary>성공 결과창에서 다음 버튼을 표시할지 판정합니다.</summary>
    /// <returns>저장 완료 후 입장 가능한 다음 원본이며 없으면 null입니다.</returns>
    public StageData GetNextStage()
    {
        if (!CurrentStage || HasUnsavedChanges) return null;
        var next = Catalog.GetNext(CurrentStageId);
        return next && CanEnterStage(next.StageId) ? next : null;
    }

    /// <summary>진행 규칙을 다시 실행하지 않고 미저장 기록만 재시도합니다.</summary>
    /// <returns>초기화된 기록에 미저장 변경이 남지 않으면 true입니다.</returns>
    public bool RetrySave()
    {
        if (!IsInitialized) return false;
        if (!HasUnsavedChanges) return true;
        try
        {
            _repository.Save(_progress);
            HasUnsavedChanges = false;
            LastError = null;
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            LastError = $"진행 기록을 저장하지 못했습니다. {error.Message}";
            return false;
        }
    }

    #endregion

    #region Private Methods

    /// <summary>호출자가 오류를 표시하거나 재시도할 수 있는 저장 관련 예외를 구분합니다.</summary>
    /// <param name="error">저장소에서 전달한 예외입니다.</param>
    /// <returns>파일 접근이나 데이터 검증 실패이면 true입니다.</returns>
    private static bool IsStorageError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException or System.Security.SecurityException;

    #endregion
}
