using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>스테이지 선택 화면의 해금 목록 표시, 좌우 탐색, 시작과 뒤로가기 동작을 관리합니다.</summary>
[DisallowMultipleComponent]
public sealed class StageSelectUIController : MonoBehaviour
{
    #region Constants and Fields

    [Header("진행도 및 씬 설정")]
    [Tooltip("SelectScene을 단독 실행했을 때 StageProgressManager를 초기화할 카탈로그 에셋입니다.")]
    [SerializeField] private StageCatalog _fallbackCatalog;
    [Tooltip("시작 버튼을 눌렀을 때 이동할 플레이 씬 이름입니다.")]
    [SerializeField] private string _playSceneName = "PlayScene";
    [Tooltip("뒤로가기 버튼을 눌렀을 때 이동할 타이틀 씬 이름입니다.")]
    [SerializeField] private string _titleSceneName = "TitleScene";

    [Header("스테이지 정보 표시")]
    [Tooltip("현재 선택한 스테이지 번호(STAGE-XX)를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _stageNumberText;
    [Tooltip("현재 선택한 스테이지 명칭을 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _stageNameText;
    [Tooltip("해금 목록 중 현재 위치(예: 1 / 3)를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _pageIndicatorText;
    [Tooltip("클리어한 스테이지에서만 활성화할 CLEAR 배지 오브젝트입니다.")]
    [SerializeField] private GameObject _clearBadge;
    [Tooltip("5단계 맵 미리보기 연결 전 중앙 프레임에 표시할 안내 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _previewHintText;

    [Header("탐색 및 액션 버튼")]
    [Tooltip("이전 해금 스테이지로 이동하는 버튼입니다. 첫 항목에서 비활성화됩니다.")]
    [SerializeField] private Button _prevButton;
    [Tooltip("다음 해금 스테이지로 이동하는 버튼입니다. 마지막 항목에서 비활성화됩니다.")]
    [SerializeField] private Button _nextButton;
    [Tooltip("현재 선택한 스테이지에 입장하는 시작 버튼입니다.")]
    [SerializeField] private Button _startButton;
    [Tooltip("타이틀 화면으로 돌아가는 뒤로가기 버튼입니다.")]
    [SerializeField] private Button _backButton;

    [Header("오류 안내")]
    [Tooltip("진행도 로드나 저장 오류 발생 시 표시할 안내 패널입니다.")]
    [SerializeField] private GameObject _errorPanel;
    [Tooltip("오류 사유를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _errorMessageText;
    [Tooltip("오류 복구 또는 저장 재시도를 요청하는 버튼입니다.")]
    [SerializeField] private Button _retryButton;

    // 씬 간 유지되는 진행도 관리자 참조입니다.
    private StageProgressManager _progress;
    // 해금 필터링과 경계 판정을 담당하는 순수 선택 모델입니다.
    private StageSelectModel _model;
    // 중복 구독을 막기 위해 버튼 바인딩 여부를 기억합니다.
    private bool _listenersBound;

    #endregion

    #region Public Properties

    /// <summary>현재 화면에 표시 중인 스테이지 원본이며 불러오지 못했으면 null입니다.</summary>
    public StageData CurrentStage => _model?.CurrentStage;
    /// <summary>선택 화면에 노출된 해금 및 클리어 스테이지 수입니다.</summary>
    public int VisibleStageCount => _model?.VisibleCount ?? 0;
    /// <summary>현재 선택 중인 항목의 표시 인덱스이며 항목이 없으면 -1입니다.</summary>
    public int CurrentIndex => _model?.CurrentIndex ?? -1;
    /// <summary>현재 선택 중인 스테이지가 클리어 상태이면 true입니다.</summary>
    public bool IsCurrentStageCleared => _model?.IsCurrentCleared == true;
    /// <summary>표시 중인 스테이지가 바뀌거나 최초 확정될 때 맵 미리보기 등에 알립니다.</summary>
    public event Action<StageData> SelectedStageChanged;
    /// <summary>씬 전환 처리를 테스트에서 대체할 수 있도록 내부 훅으로 제공합니다.</summary>
    internal Func<string, bool> SceneLoader { get; set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>초기 실행 시 버튼 구독과 진행도 조회를 마치고 첫 화면을 그립니다.</summary>
    private void Start()
    {
        BindListeners();
        InitializeAndRefresh();
    }

    /// <summary>활성화 시 버튼 클릭 이벤트를 연결합니다.</summary>
    private void OnEnable()
    {
        BindListeners();
    }

    /// <summary>비활성화 시 버튼 클릭 이벤트 구독을 해제합니다.</summary>
    private void OnDisable()
    {
        UnbindListeners();
    }

    /// <summary>오류 팝업이 닫혀 있을 때 키보드 좌우 탐색, 시작과 뒤로가기 단축키를 처리합니다.</summary>
    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (_errorPanel && _errorPanel.activeSelf) return;

        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
            MovePrevious();
        else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            MoveNext();
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
            keyboard.spaceKey.wasPressedThisFrame)
            StartSelectedStage();
        else if (keyboard.escapeKey.wasPressedThisFrame)
            ReturnToTitle();
    }

    #endregion

    #region Public Methods

    /// <summary>진행 관리자의 최신 기록으로 해금 목록과 화면 표시를 다시 맞춥니다.</summary>
    /// <param name="preferredStageId">유지하려는 스테이지 ID입니다. null이면 최신 미클리어 해금 스테이지를 선택합니다.</param>
    public void RefreshStages(string preferredStageId = null)
    {
        _progress = ResolveProgressManager();
        if (!_progress || !_progress.IsInitialized || !_progress.Catalog)
        {
            _model = null;
            ShowError(_progress && !string.IsNullOrEmpty(_progress.LastError)
                ? _progress.LastError
                : "스테이지 진행 정보를 불러오지 못했습니다.");
            ApplyEmptyView();
            return;
        }

        // 이전 플레이 씬의 미정리 입장 상태가 남아 있으면 안전하게 비웁니다.
        if (_progress.CurrentStage && string.IsNullOrEmpty(_progress.SelectedStageId))
            _progress.LeaveStage();

        if (_model == null)
            _model = new StageSelectModel(_progress.Catalog, _progress.GetStageState);
        else
            _model.Refresh(preferredStageId);

        if (_progress.HasUnsavedChanges)
            ShowError(_progress.LastError ?? "저장되지 않은 진행 기록이 있습니다. 저장을 다시 시도하세요.");
        else
            HideError();

        ApplyView(notifyStageChanged: true);
    }

    /// <summary>이전 해금 스테이지로 이동하고 화면과 미리보기 알림을 갱신합니다.</summary>
    /// <returns>실제로 이전 스테이지로 이동했으면 true입니다.</returns>
    public bool MovePrevious()
    {
        if (_model == null || !_model.MovePrevious()) return false;
        ApplyView(notifyStageChanged: true);
        return true;
    }

    /// <summary>다음 해금 스테이지로 이동하고 화면과 미리보기 알림을 갱신합니다.</summary>
    /// <returns>실제로 다음 스테이지로 이동했으면 true입니다.</returns>
    public bool MoveNext()
    {
        if (_model == null || !_model.MoveNext()) return false;
        ApplyView(notifyStageChanged: true);
        return true;
    }

    /// <summary>현재 선택한 해금 스테이지의 입장을 예약하고 플레이 씬으로 이동합니다.</summary>
    /// <returns>입장 예약과 씬 전환 요청을 모두 마쳤으면 true입니다.</returns>
    public bool StartSelectedStage()
    {
        var stage = CurrentStage;
        if (!stage || !_progress || !_progress.IsInitialized) return false;
        if (!_progress.TrySelectStage(stage.StageId))
        {
            ShowError(_progress.LastError ?? "선택한 스테이지에 입장할 수 없습니다.");
            ApplyView(notifyStageChanged: false);
            return false;
        }

        if (LoadScene(_playSceneName)) return true;
        // 빌드 목록 미등록 등으로 씬을 열지 못하면 예약만 정리해 다시 선택할 수 있게 합니다.
        _progress.LeaveStage();
        ShowError($"'{_playSceneName}' 씬을 불러올 수 없습니다. Build Settings 등록을 확인하세요.");
        return false;
    }

    /// <summary>선택 화면을 떠나 타이틀 씬으로 돌아갑니다.</summary>
    /// <returns>타이틀 씬 전환 요청에 성공하면 true입니다.</returns>
    public bool ReturnToTitle()
    {
        if (_progress && !_progress.HasUnsavedChanges)
            _progress.LeaveStage();
        if (LoadScene(_titleSceneName)) return true;
        ShowError($"'{_titleSceneName}' 씬을 불러올 수 없습니다. Build Settings 등록을 확인하세요.");
        return false;
    }

    /// <summary>오류 안내 패널에서 초기화 또는 미저장 기록 저장을 다시 시도합니다.</summary>
    public void RetryRecovery()
    {
        _progress = ResolveProgressManager();
        if (_progress && !_progress.IsInitialized && _fallbackCatalog)
            _progress.TryInitialize(_fallbackCatalog, new JsonSaveRepository());
        else if (_progress && _progress.HasUnsavedChanges)
            _progress.RetrySave();

        RefreshStages(CurrentStage ? CurrentStage.StageId : null);
    }

    #endregion

    #region Private Methods

    /// <summary>초기 실행 시 진행 관리자를 준비하고 첫 화면 표시를 적용합니다.</summary>
    private void InitializeAndRefresh() => RefreshStages();

    /// <summary>버튼 클릭 리스너를 한 번만 등록합니다.</summary>
    private void BindListeners()
    {
        if (_listenersBound) return;
        _listenersBound = true;
        if (_prevButton) _prevButton.onClick.AddListener(HandlePrevClicked);
        if (_nextButton) _nextButton.onClick.AddListener(HandleNextClicked);
        if (_startButton) _startButton.onClick.AddListener(HandleStartClicked);
        if (_backButton) _backButton.onClick.AddListener(HandleBackClicked);
        if (_retryButton) _retryButton.onClick.AddListener(RetryRecovery);
    }

    /// <summary>등록한 버튼 클릭 리스너를 해제합니다.</summary>
    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        _listenersBound = false;
        if (_prevButton) _prevButton.onClick.RemoveListener(HandlePrevClicked);
        if (_nextButton) _nextButton.onClick.RemoveListener(HandleNextClicked);
        if (_startButton) _startButton.onClick.RemoveListener(HandleStartClicked);
        if (_backButton) _backButton.onClick.RemoveListener(HandleBackClicked);
        if (_retryButton) _retryButton.onClick.RemoveListener(RetryRecovery);
    }

    /// <summary>UnityEvent 시그니처에 맞춰 이전 이동을 호출합니다.</summary>
    private void HandlePrevClicked() => MovePrevious();

    /// <summary>UnityEvent 시그니처에 맞춰 다음 이동을 호출합니다.</summary>
    private void HandleNextClicked() => MoveNext();

    /// <summary>UnityEvent 시그니처에 맞춰 스테이지 시작을 호출합니다.</summary>
    private void HandleStartClicked() => StartSelectedStage();

    /// <summary>UnityEvent 시그니처에 맞춰 타이틀 복귀를 호출합니다.</summary>
    private void HandleBackClicked() => ReturnToTitle();

    /// <summary>기존 싱글톤을 우선 사용하고, 단독 실행 시에만 폴백 카탈로그로 관리자를 생성합니다.</summary>
    /// <returns>사용할 진행 관리자이며 생성할 수 없으면 null입니다.</returns>
    private StageProgressManager ResolveProgressManager()
    {
        if (StageProgressManager.Instance) return StageProgressManager.Instance;
        if (!_fallbackCatalog) return null;

        var root = new GameObject("StageProgressManager");
        root.SetActive(false);
        var manager = root.AddComponent<StageProgressManager>();
        manager.TryInitialize(_fallbackCatalog, new JsonSaveRepository());
        root.SetActive(true);
        return manager;
    }

    /// <summary>현재 모델 상태를 텍스트, 배지, 버튼 활성 여부와 미리보기 이벤트에 반영합니다.</summary>
    /// <param name="notifyStageChanged">SelectedStageChanged 이벤트를 발행할지 여부입니다.</param>
    private void ApplyView(bool notifyStageChanged)
    {
        var stage = CurrentStage;
        if (!stage)
        {
            ApplyEmptyView();
            return;
        }

        if (_stageNumberText) _stageNumberText.text = stage.StageId;
        if (_stageNameText) _stageNameText.text = string.IsNullOrWhiteSpace(stage.StageName)
            ? stage.name
            : stage.StageName;
        if (_pageIndicatorText) _pageIndicatorText.text = $"{_model.CurrentIndex + 1} / {_model.VisibleCount}";
        if (_clearBadge) _clearBadge.SetActive(_model.IsCurrentCleared);
        if (_previewHintText)
        {
            string desc = string.IsNullOrWhiteSpace(stage.Description)
                ? "맵 미리보기 영역\n(다음 단계에서 6면 큐브 미리보기가 표시됩니다)"
                : stage.Description;
            _previewHintText.text = desc;
        }

        if (_prevButton) _prevButton.interactable = _model.CanMovePrevious;
        if (_nextButton) _nextButton.interactable = _model.CanMoveNext;
        if (_startButton) _startButton.interactable = _progress && !_progress.HasUnsavedChanges;

        if (notifyStageChanged)
            SelectedStageChanged?.Invoke(stage);
    }

    /// <summary>표시할 해금 스테이지가 없을 때 UI를 안전한 빈 상태로 맞춥니다.</summary>
    private void ApplyEmptyView()
    {
        if (_stageNumberText) _stageNumberText.text = "---";
        if (_stageNameText) _stageNameText.text = "스테이지 없음";
        if (_pageIndicatorText) _pageIndicatorText.text = "0 / 0";
        if (_clearBadge) _clearBadge.SetActive(false);
        if (_prevButton) _prevButton.interactable = false;
        if (_nextButton) _nextButton.interactable = false;
        if (_startButton) _startButton.interactable = false;
    }

    /// <summary>오류 안내 패널을 표시하고 문구를 갱신합니다.</summary>
    /// <param name="message">사용자에게 보여 줄 오류 설명입니다.</param>
    private void ShowError(string message)
    {
        if (_errorMessageText) _errorMessageText.text = message;
        if (_errorPanel) _errorPanel.SetActive(true);
    }

    /// <summary>오류 안내 패널을 숨깁니다.</summary>
    private void HideError()
    {
        if (_errorPanel) _errorPanel.SetActive(false);
    }

    /// <summary>주입된 테스트 훅 또는 SceneManager를 통해 대상 씬으로 이동합니다.</summary>
    /// <param name="sceneName">불러올 대상 씬 이름입니다.</param>
    /// <returns>씬 로드 요청을 실행했으면 true이고 로드할 수 없으면 false입니다.</returns>
    private bool LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return false;
        if (SceneLoader != null) return SceneLoader(sceneName);
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"'{sceneName}' 씬이 Build Settings에 등록되지 않았습니다.", this);
            return false;
        }
        SceneManager.LoadScene(sceneName);
        return true;
    }

    #endregion
}
