using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>타이틀 화면의 게임 시작, 진행도 초기화 오류 안내와 게임 종료 버튼을 관리합니다.</summary>
[DisallowMultipleComponent]
public sealed class TitleSceneController : MonoBehaviour
{
    #region Constants and Fields

    [Header("진행도 및 씬 설정")]
    [Tooltip("진행도 초기화 재시도에 사용할 StageCatalog 에셋입니다.")]
    [SerializeField] private StageCatalog _stageCatalog;
    [Tooltip("게임 시작 버튼을 눌렀을 때 이동할 스테이지 선택 씬 이름입니다.")]
    [SerializeField] private string _selectSceneName = "SelectScene";

    [Header("타이틀 버튼")]
    [Tooltip("스테이지 선택 화면으로 이동하는 시작 버튼입니다.")]
    [SerializeField] private Button _startButton;
    [Tooltip("게임을 종료하는 버튼입니다.")]
    [SerializeField] private Button _exitButton;

    [Header("오류 안내")]
    [Tooltip("진행 기록을 불러오지 못했을 때 표시할 안내 패널입니다.")]
    [SerializeField] private GameObject _errorPanel;
    [Tooltip("오류 사유를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _errorMessageText;
    [Tooltip("진행 기록 로드를 다시 시도하는 버튼입니다.")]
    [SerializeField] private Button _retryButton;

    // 버튼 이벤트 중복 등록을 막기 위한 상태입니다.
    private bool _listenersBound;

    #endregion

    #region Public Properties

    /// <summary>테스트에서 씬 전환을 가로채거나 확인할 수 있는 내부 훅입니다.</summary>
    internal Func<string, bool> SceneLoader { get; set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>초기 실행 시 버튼 연결을 마치고 진행도 오류 패널을 기본 숨김 처리합니다.</summary>
    private void Start()
    {
        BindListeners();
        HideError();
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

    #endregion

    #region Public Methods

    /// <summary>진행 관리자 초기화를 확인한 뒤 스테이지 선택 화면으로 이동합니다.</summary>
    /// <returns>초기화 확인과 씬 전환 요청을 모두 마쳤으면 true입니다.</returns>
    public bool StartGame()
    {
        var manager = ResolveManager();
        if (!manager || !manager.IsInitialized)
        {
            ShowError(manager && !string.IsNullOrEmpty(manager.LastError)
                ? manager.LastError
                : "진행 기록을 불러오지 못했습니다. 다시 시도해 주세요.");
            return false;
        }

        if (manager.HasUnsavedChanges)
        {
            ShowError(manager.LastError ?? "저장되지 않은 진행 기록이 있습니다. 저장을 다시 시도해 주세요.");
            return false;
        }

        if (LoadScene(_selectSceneName)) return true;
        ShowError($"'{_selectSceneName}' 씬을 불러올 수 없습니다. Build Settings 등록을 확인하세요.");
        return false;
    }

    /// <summary>오류 안내 패널에서 진행도 초기화 또는 미저장 기록 저장을 다시 시도합니다.</summary>
    public void RetryInitialization()
    {
        var manager = ResolveManager();
        if (manager && manager.IsInitialized && manager.HasUnsavedChanges)
            manager.RetrySave();

        if (manager && manager.IsInitialized && !manager.HasUnsavedChanges)
        {
            HideError();
            return;
        }

        ShowError(manager && !string.IsNullOrEmpty(manager.LastError)
            ? manager.LastError
            : "진행 기록을 복구하지 못했습니다.");
    }

    /// <summary>애플리케이션을 종료합니다. 에디터 실행 중에는 플레이 모드를 중지합니다.</summary>
    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    #endregion

    #region Private Methods

    /// <summary>버튼 클릭 리스너를 한 번만 등록합니다.</summary>
    private void BindListeners()
    {
        if (_listenersBound) return;
        _listenersBound = true;
        if (_startButton) _startButton.onClick.AddListener(HandleStartClicked);
        if (_exitButton) _exitButton.onClick.AddListener(ExitGame);
        if (_retryButton) _retryButton.onClick.AddListener(RetryInitialization);
    }

    /// <summary>등록한 버튼 클릭 리스너를 해제합니다.</summary>
    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        _listenersBound = false;
        if (_startButton) _startButton.onClick.RemoveListener(HandleStartClicked);
        if (_exitButton) _exitButton.onClick.RemoveListener(ExitGame);
        if (_retryButton) _retryButton.onClick.RemoveListener(RetryInitialization);
    }

    /// <summary>UnityEvent 시그니처에 맞춰 게임 시작을 호출합니다.</summary>
    private void HandleStartClicked() => StartGame();

    /// <summary>활성 StageProgressManager를 찾고 미초기화 상태이면 카탈로그로 재초기화를 시도합니다.</summary>
    /// <returns>찾거나 생성한 진행 관리자이며 카탈로그가 없으면 null입니다.</returns>
    private StageProgressManager ResolveManager()
    {
        var manager = StageProgressManager.Instance;
        if (!manager && _stageCatalog)
        {
            var root = new GameObject("StageProgressManager");
            root.SetActive(false);
            manager = root.AddComponent<StageProgressManager>();
            manager.TryInitialize(_stageCatalog, new JsonSaveRepository());
            root.SetActive(true);
            return manager;
        }

        if (manager && !manager.IsInitialized && _stageCatalog)
            manager.TryInitialize(_stageCatalog, new JsonSaveRepository());

        return manager;
    }

    /// <summary>오류 안내 패널을 표시합니다.</summary>
    /// <param name="message">표시할 오류 문구입니다.</param>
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

    /// <summary>테스트 훅 또는 SceneManager를 통해 지정한 씬으로 전환합니다.</summary>
    /// <param name="sceneName">불러올 씬 이름입니다.</param>
    /// <returns>전환 요청이 가능해 실행했으면 true입니다.</returns>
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
