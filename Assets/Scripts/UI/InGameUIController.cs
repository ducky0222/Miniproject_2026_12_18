using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>인게임 버튼을 현재 맵에 연결하고 진행 상태와 팝업에 맞춰 조작 가능 여부를 반영합니다.</summary>
[DisallowMultipleComponent]
public sealed class InGameUIController : MonoBehaviour
{
    #region Constants and Fields

    /// <summary>스테이지 파일 이름이 바뀌어도 같은 스테이지에 힌트를 제공합니다.</summary>
    [System.Serializable]
    private sealed class StageHint
    {
        // 힌트가 적용되는 원본 데이터입니다.
        [Tooltip("안내할 스테이지를 연결하세요.")] public StageData Stage = null;
        // 정답을 직접 제시하지 않는 단계별 안내입니다.
        [Tooltip("물음표 버튼을 누르면 표시할 문장입니다."), TextArea] public string Message = string.Empty;
    }

    // 시작과 방향 전환은 기존 맵과 CubePreviewController의 연결을 사용합니다.
    [Tooltip("플레이 중인 큐브 맵입니다.")]
    [SerializeField] private PlayableCubemap _map;
    // 상단 스테이지 이름과 진행 단계입니다.
    [Tooltip("스테이지 번호 또는 테스트 예제 이름을 표시합니다.")]
    [SerializeField] private Text _title;
    [Tooltip("현재 진행 단계를 표시합니다.")]
    [SerializeField] private Text _status;
    [Tooltip("스테이지 번호 또는 테스트 예제 이름을 표시할 TMP 텍스트입니다. 연결되면 Legacy Text 대신 우선 갱신합니다.")]
    [SerializeField] private TMP_Text _titleTmp;
    [Tooltip("현재 진행 단계를 표시할 TMP 텍스트입니다. 연결되면 Legacy Text 대신 우선 갱신합니다.")]
    [SerializeField] private TMP_Text _statusTmp;
    // 배치와 실행 중 사용 가능한 조작입니다.
    [Tooltip("직전 한 걸음을 취소합니다.")]
    [SerializeField] private Button _undo;
    [Tooltip("NPC 실행 직전 배치로 복귀합니다.")]
    [SerializeField] private Button _restart;
    [Tooltip("최초 배치로 초기화할지 확인합니다.")]
    [SerializeField] private Button _reset;
    [Tooltip("일시정지와 계속하기를 전환합니다.")]
    [SerializeField] private Button _pause;
    [Tooltip("현재 스테이지 힌트를 엽니다.")]
    [SerializeField] private Button _hint;
    [Tooltip("스테이지별 힌트 목록입니다.")]
    [SerializeField] private StageHint[] _hints;
    // 힌트와 초기화 확인에 공통으로 쓰는 모달입니다.
    [Tooltip("클릭을 차단하는 배경을 포함한 팝업입니다.")]
    [SerializeField] private GameObject _dialog;
    [Tooltip("팝업의 제목입니다.")]
    [SerializeField] private Text _heading;
    [Tooltip("팝업의 안내 문구입니다.")]
    [SerializeField] private Text _message;
    [Tooltip("팝업의 제목을 표시할 TMP 텍스트입니다. 연결되면 Legacy Text 대신 우선 갱신합니다.")]
    [SerializeField] private TMP_Text _headingTmp;
    [Tooltip("팝업의 안내 문구를 표시할 TMP 텍스트입니다. 연결되면 Legacy Text 대신 우선 갱신합니다.")]
    [SerializeField] private TMP_Text _messageTmp;
    [Tooltip("확인 또는 닫기 버튼입니다.")]
    [SerializeField] private Button _confirm;
    [Tooltip("초기화 취소 버튼입니다.")]
    [SerializeField] private Button _cancel;

    // 상태 변경과 키 입력을 한 맵의 매니저로 제한합니다.
    private GameStateManager _manager;
    // 팝업이 열린 이유에 따라 확인 버튼의 동작을 결정합니다.
    private bool _confirming;
    // 일시정지 팝업에서 전달한 사용자 정의 확인 동작입니다.
    private Action _customConfirmAction;
    // Esc로 확인창을 닫은 같은 프레임에 일시정지 팝업까지 닫히지 않도록 기록합니다.
    private int _closedDialogFrame = -1;
    // 이동 중에도 행동 취소 권한이 달라지므로 레이블을 캐시합니다.
    private Text _undoLabel;
    private TMP_Text _undoTmpLabel;
    // 최초 OnEnable은 Start보다 먼저 실행되므로 구독이 중복되지 않도록 구분합니다.
    private bool _started;

    #endregion

    #region Public Properties

    /// <summary>확인 또는 힌트 팝업이 현재 열려 있으면 true입니다.</summary>
    public bool IsDialogOpen => _dialog && _dialog.activeSelf;
    /// <summary>이번 프레임에 Esc 등으로 팝업을 닫았으면 true입니다.</summary>
    internal bool ClosedDialogThisFrame => _closedDialogFrame == Time.frameCount;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>다른 컴포넌트의 초기 배치가 완료된 후 기존 표시와 버튼을 동기화합니다.</summary>
    private void Start()
    {
        _manager = _map.Manager;
        if (_undo)
        {
            _undoLabel = _undo.GetComponentInChildren<Text>();
            _undoTmpLabel = _undo.GetComponentInChildren<TMP_Text>();
        }
        _started = true;
        Bind();
    }

    /// <summary>재활성화 시 구독을 복원합니다.</summary>
    private void OnEnable()
    {
        if (_started) Bind();
    }

    /// <summary>비활성화할 때 남은 클릭 구독과 팝업 잠금을 해제합니다.</summary>
    private void OnDisable()
    {
        if (!_started) return;
        CloseDialog();
        if (_manager) _manager.StateChanged -= OnStateChanged;
        if (!_map) return;
        _map.BoardLoaded -= RefreshBoard;
        if (_pause) _pause.onClick.RemoveListener(_map.TogglePause);
        if (_restart) _restart.onClick.RemoveListener(_map.RestoreRun);
        if (_undo) _undo.onClick.RemoveListener(_map.UndoStep);
        if (_reset) _reset.onClick.RemoveListener(AskReset);
        if (_hint) _hint.onClick.RemoveListener(ShowHint);
        if (_confirm) _confirm.onClick.RemoveListener(Confirm);
        if (_cancel) _cancel.onClick.RemoveListener(CloseDialog);
    }

    /// <summary>Esc로 팝업을 닫고 Z 입력 한 번마다 유효한 행동 하나만 취소합니다.</summary>
    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (_dialog && _dialog.activeSelf)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) CloseDialog();
        }
        else if (keyboard.zKey.wasPressedThisFrame) _map.UndoStep();
    }

    /// <summary>상태 변경 없이 이력이 생겨도 뒤로가기 버튼 외형을 동기화하며 짧은 동작 중에는 색을 유지합니다.</summary>
    private void LateUpdate()
    {
        if (!_undo) return;
        bool canUndo = _map.CanDisplayUndo;
        if (_undo.interactable == canUndo) return;
        _undo.interactable = canUndo;
        var labelColor = canUndo ? Color.white : Color.gray;
        if (_undoLabel) _undoLabel.color = labelColor;
        if (_undoTmpLabel) _undoTmpLabel.color = labelColor;
    }

    #endregion

    #region Public Methods

    /// <summary>일시정지 메뉴 등에서 공통 확인 팝업을 열고 확인 시 지정한 동작을 실행합니다.</summary>
    /// <param name="heading">확인 팝업 제목입니다.</param>
    /// <param name="message">확인 팝업 안내 문구입니다.</param>
    /// <param name="onConfirm">사용자가 확인 버튼을 눌렀을 때 실행할 콜백입니다.</param>
    public void OpenConfirmDialog(string heading, string message, Action onConfirm)
    {
        if (!_dialog || _dialog.activeSelf || onConfirm == null) return;
        _customConfirmAction = onConfirm;
        SetText(_heading, _headingTmp, heading);
        SetText(_message, _messageTmp, message);
        OpenDialog(reset: true);
    }

    #endregion

    #region Private Methods

    /// <summary>인스펙터에서 지정한 버튼을 한 번씩 구독합니다.</summary>
    private void Bind()
    {
        _manager.StateChanged += OnStateChanged;
        _map.BoardLoaded += RefreshBoard;
        if (_pause) _pause.onClick.AddListener(_map.TogglePause);
        if (_restart) _restart.onClick.AddListener(_map.RestoreRun);
        if (_undo) _undo.onClick.AddListener(_map.UndoStep);
        if (_reset) _reset.onClick.AddListener(AskReset);
        if (_hint) _hint.onClick.AddListener(ShowHint);
        if (_confirm) _confirm.onClick.AddListener(Confirm);
        if (_cancel) _cancel.onClick.AddListener(CloseDialog);
        if (_dialog) _dialog.SetActive(false);
        RefreshBoard();
    }

    /// <summary>힌트를 읽는 도중 NPC가 도착하거나 실패해도 결과가 가려지지 않게 합니다.</summary>
    /// <param name="before">전환 전 단계입니다.</param>
    /// <param name="after">전환이 확정된 단계입니다.</param>
    private void OnStateChanged(GameState before, GameState after)
    {
        CloseDialog();
        RefreshState(after);
    }

    /// <summary>같은 배치 단계에서 스테이지나 예제만 바뀌는 경우에도 갱신합니다.</summary>
    private void RefreshBoard()
    {
        SetText(_title, _titleTmp, _map.BoardTitle);
        RefreshState(_manager.CurrentState);
    }

    /// <summary>상태에 따른 문구와 권한을 함께 적용합니다.</summary>
    /// <param name="state">현재 진행 단계입니다.</param>
    private void RefreshState(GameState state)
    {
        SetText(_status, _statusTmp, state switch
        {
            GameState.Placement => "맵 배치 단계",
            GameState.PlacementPaused => "일시정지",
            GameState.NpcRunning => "NPC 이동 단계",
            GameState.Observing => "관찰 모드",
            GameState.Failure => "실패 · 복구 중",
            GameState.Cleared => "스테이지 성공",
            _ => "준비 중"
        });
        bool pausedPlacement = state == GameState.PlacementPaused;
        bool resume = _manager.Can(GameAction.Resume);
        if (_pause)
        {
            _pause.interactable = resume || _manager.Can(GameAction.Pause);
            SetButtonLabel(_pause, resume ? "▶" : "Ⅱ");
        }
        if (_restart)
        {
            _restart.interactable = _manager.Can(GameAction.Restart);
            SetButtonLabelColor(_restart, _restart.interactable ? Color.white : Color.gray);
        }
        if (_reset)
        {
            _reset.interactable = pausedPlacement || _manager.Can(GameAction.ResetStage) || _manager.Can(GameAction.Retry);
            SetButtonLabel(_reset, state == GameState.Cleared ? "다시하기" : "초기화");
        }
        if (_hint) _hint.interactable = pausedPlacement || _manager.Can(GameAction.Hint, true);
    }

    /// <summary>성공 후 다시하기 또는 진행 중 초기화를 확인합니다.</summary>
    private void AskReset()
    {
        if (!_reset || !_reset.interactable || _dialog.activeSelf ||
            (!_manager.Can(GameAction.ResetStage) && !_manager.Can(GameAction.Retry))) return;
        _customConfirmAction = null;
        SetText(_heading, _headingTmp, _manager.CurrentState == GameState.Cleared ? "다시하기" : "스테이지 초기화");
        SetText(_message, _messageTmp, "처음 배치로 돌아갈까요?\n현재 배치와 뒤로가기 기록이 사라집니다.");
        OpenDialog(true);
    }

    /// <summary>현재 스테이지에 지정된 힌트 또는 테스트용 공통 안내를 표시합니다.</summary>
    private void ShowHint()
    {
        if (!_hint || !_hint.interactable || _dialog.activeSelf || !_manager.Can(GameAction.Hint, true)) return;
        _customConfirmAction = null;
        SetText(_heading, _headingTmp, "힌트");
        string message = "NPC는 앞, 오른쪽, 왼쪽 순서로 길을 찾습니다.\n막아야 하는 길을 먼저 살펴보세요.";
        foreach (var hint in _hints)
            if (hint != null && hint.Stage && hint.Stage == _map.CurrentStage && !string.IsNullOrWhiteSpace(hint.Message))
            {
                message = hint.Message;
                break;
            }
        SetText(_message, _messageTmp, message);
        OpenDialog(false);
    }

    /// <summary>팝업의 목적에 맞게 버튼 표시와 배경 입력을 제어합니다.</summary>
    /// <param name="reset">초기화 또는 이탈을 확인할 때만 취소 버튼을 표시합니다.</param>
    private void OpenDialog(bool reset)
    {
        _confirming = reset;
        _map.BeginDialog(reset);
        _cancel.gameObject.SetActive(reset);
        SetButtonLabel(_confirm, reset ? "확인" : "닫기");
        _confirm.GetComponent<RectTransform>().anchoredPosition = new Vector2(reset ? 144 : 0, -105);
        _dialog.SetActive(true);
    }

    /// <summary>확인창에서 동의했을 때만 지정한 동작 또는 최초 상태를 적용합니다.</summary>
    private void Confirm()
    {
        if (!_dialog || !_dialog.activeSelf) return;
        bool reset = _confirming;
        var customAction = _customConfirmAction;
        CloseDialog();
        if (customAction != null) customAction.Invoke();
        else if (reset) _map.RestartStage();
    }

    /// <summary>취소 또는 닫기 시 현재 보드를 유지합니다.</summary>
    private void CloseDialog()
    {
        if (!_dialog || !_dialog.activeSelf) return;
        _dialog.SetActive(false);
        _closedDialogFrame = Time.frameCount;
        if (_map) _map.EndDialog();
        _confirming = false;
        _customConfirmAction = null;
    }

    /// <summary>Legacy Text와 TMP_Text 중 연결된 컴포넌트에 문구를 반영합니다.</summary>
    /// <param name="legacy">기존 Legacy Text 참조입니다.</param>
    /// <param name="tmp">신규 TMP_Text 참조입니다.</param>
    /// <param name="value">표시할 문자열입니다.</param>
    private static void SetText(Text legacy, TMP_Text tmp, string value)
    {
        if (tmp) tmp.text = value;
        if (legacy) legacy.text = value;
    }

    /// <summary>버튼 자식의 Legacy Text 또는 TMP_Text 문구를 갱신합니다.</summary>
    /// <param name="button">문구를 바꿀 대상 버튼입니다.</param>
    /// <param name="value">표시할 문자열입니다.</param>
    private static void SetButtonLabel(Button button, string value)
    {
        if (!button) return;
        var tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp) tmp.text = value;
        var legacy = button.GetComponentInChildren<Text>(true);
        if (legacy) legacy.text = value;
    }

    /// <summary>버튼 자식의 Legacy Text 또는 TMP_Text 색상을 갱신합니다.</summary>
    /// <param name="button">색상을 바꿀 대상 버튼입니다.</param>
    /// <param name="color">적용할 글자 색상입니다.</param>
    private static void SetButtonLabelColor(Button button, Color color)
    {
        if (!button) return;
        var tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp) tmp.color = color;
        var legacy = button.GetComponentInChildren<Text>(true);
        if (legacy) legacy.color = color;
    }

    #endregion
}
