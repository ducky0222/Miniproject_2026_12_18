using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>PlayScene에서 맵 배치 중·NPC 이동 중 일시정지 팝업의 표시, 버튼 권한과 확인 동작을 제어합니다.</summary>
[DisallowMultipleComponent]
public sealed class PlayPausePopupUI : MonoBehaviour
{
    #region Constants and Fields

    [Header("연결 참조")]
    [Tooltip("진행 상태와 일시정지·복구 요청을 처리할 PlayableCubemap입니다.")]
    [SerializeField] private PlayableCubemap _map;
    [Tooltip("초기화·스테이지 선택·게임 종료 확인창을 공유할 InGameUIController입니다.")]
    [SerializeField] private InGameUIController _uiController;
    [Tooltip("스테이지 선택 버튼을 눌렀을 때 이동할 씬 이름입니다.")]
    [SerializeField] private string _selectSceneName = "SelectScene";

    [Header("팝업 UI 요소")]
    [Tooltip("어두운 전체 화면 배경을 포함한 일시정지 팝업 루트 오브젝트입니다.")]
    [SerializeField] private GameObject _popupRoot;
    [Tooltip("일시정지 단계 제목(맵 배치 중 일시정지 / NPC 이동 중 일시정지)을 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _titleText;
    [Tooltip("하단 강조 안내 문구를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _primaryHintText;
    [Tooltip("하단 보조 안내 문구를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _secondaryHintText;

    [Header("2x3 메뉴 버튼")]
    [Tooltip("중단된 맵 배치 또는 NPC 이동을 재개하는 버튼입니다.")]
    [SerializeField] private Button _resumeButton;
    [Tooltip("NPC 실행 직전 배치로 복구하는 버튼입니다. 맵 배치 중 일시정지에서는 비활성화됩니다.")]
    [SerializeField] private Button _restartButton;
    [Tooltip("재시작 버튼 배경 이미지입니다. 활성·비활성 상태 색상을 전환합니다.")]
    [SerializeField] private Image _restartButtonBackground;
    [Tooltip("재시작 버튼 라벨 텍스트입니다. 활성·비활성 상태 글자 색상을 전환합니다.")]
    [SerializeField] private TMP_Text _restartButtonLabel;
    [Tooltip("최초 스테이지 배치로 초기화하는 버튼입니다.")]
    [SerializeField] private Button _resetButton;
    [Tooltip("추후 환경설정 팝업을 연결할 버튼 자리입니다.")]
    [SerializeField] private Button _settingsButton;
    [Tooltip("확인 후 스테이지 선택 화면으로 이동하는 버튼입니다.")]
    [SerializeField] private Button _stageSelectButton;
    [Tooltip("확인 후 게임을 종료하는 버튼입니다.")]
    [SerializeField] private Button _exitButton;

    [Header("재시작 버튼 상태 색상")]
    [Tooltip("NPC 이동 중 일시정지에서 재시작 버튼이 활성화될 때의 배경 색입니다.")]
    [SerializeField] private Color _activeButtonColor = new(0.26f, 0.39f, 0.31f, 1f);
    [Tooltip("맵 배치 중 일시정지에서 재시작 버튼이 비활성화될 때의 배경 색입니다.")]
    [SerializeField] private Color _disabledButtonColor = new(0.84f, 0.86f, 0.84f, 1f);
    [Tooltip("활성화된 버튼 글자 색입니다.")]
    [SerializeField] private Color _activeLabelColor = Color.white;
    [Tooltip("비활성화된 재시작 버튼 글자 색입니다.")]
    [SerializeField] private Color _disabledLabelColor = new(0.50f, 0.53f, 0.51f, 1f);

    // 현재 맵의 진행 상태 매니저입니다.
    private GameStateManager _manager;
    // 버튼과 상태 이벤트의 중복 구독을 막기 위한 상태입니다.
    private bool _started;

    #endregion

    #region Public Properties

    /// <summary>일시정지 팝업이 현재 화면에 표시 중이면 true입니다.</summary>
    public bool IsOpen => _popupRoot && _popupRoot.activeSelf;
    /// <summary>테스트에서 씬 전환을 가로채거나 검증할 수 있는 내부 훅입니다.</summary>
    internal Func<string, bool> SceneLoader { get; set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>초기 실행 시 게임 상태 매니저와 팝업 버튼을 연결합니다.</summary>
    private void Start()
    {
        if (_map) _manager = _map.Manager;
        _started = true;
        Bind();
    }

    /// <summary>재활성화 시 이벤트 구독을 복원합니다.</summary>
    private void OnEnable()
    {
        if (_started) Bind();
    }

    /// <summary>비활성화 시 구독과 팝업 잠금 상태를 정리합니다.</summary>
    private void OnDisable()
    {
        if (!_started) return;
        Unbind();
        if (_map) _map.SetPauseMenuOpen(false);
    }

    /// <summary>확인창이 닫혀 있을 때 Esc 키로 일시정지 팝업을 열거나 닫습니다.</summary>
    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
        if (!_map || !_manager) return;
        if (_uiController && (_uiController.IsDialogOpen || _uiController.ClosedDialogThisFrame)) return;

        if (_manager.CurrentState is GameState.Placement or GameState.PlacementPaused
            or GameState.NpcRunning or GameState.Observing)
            _map.TogglePause();
    }

    #endregion

    #region Private Methods

    /// <summary>상태 변경 이벤트와 6개 메뉴 버튼 중 활성 기능 버튼을 구독합니다.</summary>
    private void Bind()
    {
        if (_manager) _manager.StateChanged += HandleStateChanged;
        if (_resumeButton) _resumeButton.onClick.AddListener(HandleResumeClicked);
        if (_restartButton) _restartButton.onClick.AddListener(HandleRestartClicked);
        if (_resetButton) _resetButton.onClick.AddListener(HandleResetClicked);
        if (_stageSelectButton) _stageSelectButton.onClick.AddListener(HandleStageSelectClicked);
        if (_exitButton) _exitButton.onClick.AddListener(HandleExitClicked);
        ApplyState(_manager ? _manager.CurrentState : GameState.Initializing);
    }

    /// <summary>등록한 상태 변경 및 버튼 리스너를 모두 해제합니다.</summary>
    private void Unbind()
    {
        if (_manager) _manager.StateChanged -= HandleStateChanged;
        if (_resumeButton) _resumeButton.onClick.RemoveListener(HandleResumeClicked);
        if (_restartButton) _restartButton.onClick.RemoveListener(HandleRestartClicked);
        if (_resetButton) _resetButton.onClick.RemoveListener(HandleResetClicked);
        if (_stageSelectButton) _stageSelectButton.onClick.RemoveListener(HandleStageSelectClicked);
        if (_exitButton) _exitButton.onClick.RemoveListener(HandleExitClicked);
    }

    /// <summary>진행 상태 전환에 맞춰 일시정지 팝업 표시 여부와 문구·버튼 권한을 동기화합니다.</summary>
    /// <param name="before">전환 전 단계입니다.</param>
    /// <param name="after">전환이 확정된 단계입니다.</param>
    private void HandleStateChanged(GameState before, GameState after) => ApplyState(after);

    /// <summary>맵 배치 중 일시정지와 NPC 이동 중 일시정지에 맞게 팝업 구성을 갱신합니다.</summary>
    /// <param name="state">현재 확정된 게임 진행 단계입니다.</param>
    private void ApplyState(GameState state)
    {
        bool open = state is GameState.PlacementPaused or GameState.Observing;
        if (_popupRoot) _popupRoot.SetActive(open);
        if (_map) _map.SetPauseMenuOpen(open);
        if (!open) return;

        bool isNpcPause = state == GameState.Observing;
        if (_titleText) _titleText.text = isNpcPause ? "NPC 이동 중 일시정지" : "맵 배치 중 일시정지";
        if (_primaryHintText)
            _primaryHintText.text = isNpcPause ? "재시작 시 NPC 실행 직전 배치로 복구" : "재시작 버튼 비활성화";
        if (_secondaryHintText)
            _secondaryHintText.text = isNpcPause ? "계속하기를 누르면 NPC 이동 재개" : "계속하기를 누르면 중단된 맵 배치 재개";

        bool canRestart = isNpcPause && _manager && _manager.Can(GameAction.Restart);
        if (_restartButton) _restartButton.interactable = canRestart;
        if (_restartButtonBackground)
            _restartButtonBackground.color = canRestart ? _activeButtonColor : _disabledButtonColor;
        if (_restartButtonLabel)
            _restartButtonLabel.color = canRestart ? _activeLabelColor : _disabledLabelColor;
    }

    /// <summary>계속하기 클릭 시 중단된 맵 배치 또는 NPC 이동을 재개합니다.</summary>
    private void HandleResumeClicked()
    {
        if (_map) _map.RequestResume();
    }

    /// <summary>NPC 이동 중 일시정지에서 재시작 클릭 시 NPC 실행 직전 배치로 복구합니다.</summary>
    private void HandleRestartClicked()
    {
        if (_map) _map.RestoreRun();
    }

    /// <summary>초기화 클릭 시 확인 팝업을 띄우고 동의하면 최초 스테이지 배치로 복원합니다.</summary>
    private void HandleResetClicked()
    {
        if (!_map) return;
        if (_uiController)
        {
            _uiController.OpenConfirmDialog(
                "스테이지 초기화",
                "처음 배치로 돌아갈까요?\n현재 배치와 뒤로가기 기록이 사라집니다.",
                () => _map.RestartStage());
        }
        else _map.RestartStage();
    }

    /// <summary>스테이지 선택 클릭 시 확인 팝업을 띄우고 동의하면 선택 화면으로 이동합니다.</summary>
    private void HandleStageSelectClicked()
    {
        if (_uiController)
        {
            _uiController.OpenConfirmDialog(
                "스테이지 선택",
                "현재 진행 중인 배치는 저장되지 않습니다.\n스테이지 선택 화면으로 이동할까요?",
                LeaveToSelectScene);
        }
        else LeaveToSelectScene();
    }

    /// <summary>게임 종료 클릭 시 확인 팝업을 띄우고 동의하면 게임을 종료합니다.</summary>
    private void HandleExitClicked()
    {
        if (_uiController)
        {
            _uiController.OpenConfirmDialog(
                "게임 종료",
                "현재 진행 중인 배치는 저장되지 않습니다.\n게임을 종료할까요?",
                ExitGame);
        }
        else ExitGame();
    }

    /// <summary>정식 입장 상태를 정리한 뒤 스테이지 선택 씬으로 이동합니다.</summary>
    private void LeaveToSelectScene()
    {
        if (_map && _map.TryGetComponent<PlaySceneController>(out var playController))
        {
            if (!playController.TryPrepareLeave())
            {
                Debug.LogWarning("미저장 진행 기록이 있어 스테이지 선택 이동을 중단했습니다.", this);
                return;
            }
        }
        else if (StageProgressManager.Instance && !StageProgressManager.Instance.HasUnsavedChanges)
        {
            StageProgressManager.Instance.LeaveStage();
        }

        if (SceneLoader != null)
        {
            SceneLoader(_selectSceneName);
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(_selectSceneName))
        {
            Debug.LogWarning($"'{_selectSceneName}' 씬이 Build Settings에 등록되지 않았습니다.", this);
            return;
        }
        SceneManager.LoadScene(_selectSceneName);
    }

    /// <summary>애플리케이션을 종료합니다. 에디터에서는 플레이 모드를 중지합니다.</summary>
    private static void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    #endregion
}
