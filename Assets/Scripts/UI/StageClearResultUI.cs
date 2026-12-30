using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>정식 입장한 스테이지의 저장 완료 및 실패 이벤트에 맞춰 클리어 결과 팝업을 표시합니다.</summary>
[DisallowMultipleComponent]
public sealed class StageClearResultUI : MonoBehaviour
{
    #region Constants and Fields

    // 1회 생성해 공유하는 금색 트로피 프로시저럴 스프라이트입니다.
    private static Texture2D _trophyTexture;
    private static Sprite _trophySprite;

    [Header("연결 참조")]
    [Tooltip("스테이지 클리어와 보드 재로드를 제공하는 PlayableCubemap입니다.")]
    [SerializeField] private PlayableCubemap _map;
    [Tooltip("스테이지 선택 버튼을 눌렀을 때 이동할 씬 이름입니다.")]
    [SerializeField] private string _selectSceneName = "SelectScene";

    [Header("결과창 UI 요소")]
    [Tooltip("어두운 전체 화면 배경을 포함한 클리어 결과 팝업 루트 오브젝트입니다.")]
    [SerializeField] private GameObject _popupRoot;
    [Tooltip("상단 금색 트로피 아이콘을 표시할 Image입니다.")]
    [SerializeField] private Image _trophyImage;
    [Tooltip("큰 제목(STAGE CLEAR)을 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _headingText;
    [Tooltip("클리어한 스테이지 번호(예: STAGE-03 클리어)를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _stageInfoText;
    [Tooltip("저장 실패 시 오류 문구를 표시할 TMP 텍스트입니다.")]
    [SerializeField] private TMP_Text _errorText;

    [Header("결과창 액션 버튼")]
    [Tooltip("다음 스테이지로 즉시 입장하는 버튼입니다. 마지막 스테이지에서는 자동으로 숨깁니다.")]
    [SerializeField] private Button _nextStageButton;
    [Tooltip("저장 실패 시 같은 기록을 다시 저장하는 버튼입니다. 평소에는 숨깁니다.")]
    [SerializeField] private Button _retrySaveButton;
    [Tooltip("현재 스테이지를 최초 배치로 다시 시작하는 버튼입니다.")]
    [SerializeField] private Button _restartButton;
    [Tooltip("스테이지 선택 화면으로 이동하는 버튼입니다.")]
    [SerializeField] private Button _stageSelectButton;

    // 정식 입장 시 PlayableCubemap이 런타임에 부착하는 클리어 저장 컨트롤러입니다.
    private PlaySceneController _playController;
    // 중복 구독을 막기 위한 상태입니다.
    private bool _started;

    #endregion

    #region Public Properties

    /// <summary>클리어 결과 팝업이 현재 화면에 표시 중이면 true입니다.</summary>
    public bool IsOpen => _popupRoot && _popupRoot.activeSelf;
    /// <summary>테스트에서 씬 전환을 가로채거나 검증할 수 있는 내부 훅입니다.</summary>
    internal Func<string, bool> SceneLoader { get; set; }

    #endregion

    #region MonoBehaviour Methods

    /// <summary>트로피 아이콘을 준비하고 정식 입장 컨트롤러 및 버튼 이벤트를 연결합니다.</summary>
    private void Start()
    {
        EnsureTrophySprite();
        if (_trophyImage && !_trophyImage.sprite)
            _trophyImage.sprite = _trophySprite;
        if (_map) _map.TryGetComponent(out _playController);
        _started = true;
        Bind();
        Hide();
    }

    /// <summary>재활성화 시 이벤트 구독을 복원합니다.</summary>
    private void OnEnable()
    {
        if (_started) Bind();
    }

    /// <summary>비활성화 시 이벤트 구독을 해제합니다.</summary>
    private void OnDisable()
    {
        if (_started) Unbind();
    }

    #endregion

    #region Private Methods

    /// <summary>클리어·저장 실패·보드 로드 이벤트와 결과창 버튼을 구독합니다.</summary>
    private void Bind()
    {
        if (_map) _map.BoardLoaded += Hide;
        if (_playController)
        {
            _playController.ClearCompleted += HandleClearCompleted;
            _playController.SaveFailed += HandleSaveFailed;
        }
        else if (_map)
        {
            // 에디터에서 PlayScene을 단독 실행한 경우에도 진행 기록은 저장하지 않고 클리어 팝업 표시를 지원합니다.
            _map.StageCleared += HandleDirectTestCleared;
        }
        if (_nextStageButton) _nextStageButton.onClick.AddListener(HandleNextStageClicked);
        if (_retrySaveButton) _retrySaveButton.onClick.AddListener(HandleRetrySaveClicked);
        if (_restartButton) _restartButton.onClick.AddListener(HandleRestartClicked);
        if (_stageSelectButton) _stageSelectButton.onClick.AddListener(HandleStageSelectClicked);
    }

    /// <summary>등록한 모든 이벤트와 버튼 리스너를 해제합니다.</summary>
    private void Unbind()
    {
        if (_map)
        {
            _map.BoardLoaded -= Hide;
            _map.StageCleared -= HandleDirectTestCleared;
        }
        if (_playController)
        {
            _playController.ClearCompleted -= HandleClearCompleted;
            _playController.SaveFailed -= HandleSaveFailed;
        }
        if (_nextStageButton) _nextStageButton.onClick.RemoveListener(HandleNextStageClicked);
        if (_retrySaveButton) _retrySaveButton.onClick.RemoveListener(HandleRetrySaveClicked);
        if (_restartButton) _restartButton.onClick.RemoveListener(HandleRestartClicked);
        if (_stageSelectButton) _stageSelectButton.onClick.RemoveListener(HandleStageSelectClicked);
    }

    /// <summary>에디터 단독 테스트 실행에서 클리어 시 진행 저장 없이 결과창을 표시합니다.</summary>
    private void HandleDirectTestCleared()
    {
        if (_playController || !_map) return;
        HandleClearCompleted(_map.CurrentStage);
    }

    /// <summary>진행 기록 저장이 끝난 뒤 정상 성공 결과창을 표시합니다.</summary>
    /// <param name="clearedStage">클리어 및 저장이 완료된 스테이지 원본입니다.</param>
    private void HandleClearCompleted(StageData clearedStage)
    {
        if (_headingText) _headingText.text = "STAGE CLEAR";
        if (_stageInfoText)
        {
            string id = clearedStage && !string.IsNullOrEmpty(clearedStage.StageId)
                ? clearedStage.StageId
                : (_map ? _map.BoardTitle : "STAGE");
            _stageInfoText.text = $"{id} 클리어";
        }
        if (_errorText) _errorText.gameObject.SetActive(false);
        if (_retrySaveButton) _retrySaveButton.gameObject.SetActive(false);

        bool hasNext = _playController && _playController.HasNextStage;
        if (_nextStageButton) _nextStageButton.gameObject.SetActive(hasNext);
        if (_restartButton) _restartButton.gameObject.SetActive(true);
        if (_stageSelectButton) _stageSelectButton.gameObject.SetActive(true);
        if (_popupRoot) _popupRoot.SetActive(true);
    }

    /// <summary>진행 기록 저장에 실패했을 때 재시도 안내와 저장 재시도 버튼을 표시합니다.</summary>
    /// <param name="errorMessage">저장 실패 사유입니다.</param>
    private void HandleSaveFailed(string errorMessage)
    {
        var stage = _playController ? _playController.CurrentStage : null;
        if (_headingText) _headingText.text = "STAGE CLEAR";
        if (_stageInfoText)
            _stageInfoText.text = stage ? $"{stage.StageId} 클리어" : "스테이지 클리어";
        if (_errorText)
        {
            _errorText.text = string.IsNullOrWhiteSpace(errorMessage)
                ? "진행 기록을 저장하지 못했습니다. 저장을 다시 시도해 주세요."
                : errorMessage;
            _errorText.gameObject.SetActive(true);
        }
        // 미저장 상태에서는 다음 스테이지 이동과 선택 화면 이탈을 차단합니다.
        if (_nextStageButton) _nextStageButton.gameObject.SetActive(false);
        if (_stageSelectButton) _stageSelectButton.gameObject.SetActive(false);
        if (_retrySaveButton) _retrySaveButton.gameObject.SetActive(true);
        if (_restartButton) _restartButton.gameObject.SetActive(true);
        if (_popupRoot) _popupRoot.SetActive(true);
    }

    /// <summary>다음 스테이지 클릭 시 같은 씬에서 다음 스테이지를 로드하고 결과창을 닫습니다.</summary>
    private void HandleNextStageClicked()
    {
        if (!_playController) return;
        if (_playController.TryLoadNextStage()) Hide();
    }

    /// <summary>저장 재시도 클릭 시 미저장 기록을 다시 저장합니다.</summary>
    private void HandleRetrySaveClicked()
    {
        if (_playController) _playController.RetrySave();
    }

    /// <summary>다시하기 클릭 시 현재 스테이지를 최초 배치로 초기화하고 결과창을 닫습니다.</summary>
    private void HandleRestartClicked()
    {
        if (_playController && _playController.TryRestartStage()) Hide();
        else if (_map) { _map.RestartStage(); Hide(); }
    }

    /// <summary>스테이지 선택 클릭 시 입장 상태를 정리하고 선택 화면으로 이동합니다.</summary>
    private void HandleStageSelectClicked()
    {
        if (_playController && !_playController.TryPrepareLeave()) return;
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

    /// <summary>결과 팝업을 숨깁니다.</summary>
    private void Hide()
    {
        if (_popupRoot) _popupRoot.SetActive(false);
    }

    /// <summary>외부 이미지 에셋 없이 선명한 금색 트로피 실루엣 스프라이트를 1회 생성합니다.</summary>
    private static void EnsureTrophySprite()
    {
        if (_trophySprite) return;
        const int size = 128;
        _trophyTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ClearTrophyIcon",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color32[size * size];
        var gold = new Color32(242, 206, 116, 255);
        var clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size; // 0=bottom, 1=top
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size - 0.5f; // -0.5..+0.5
                float ax = Mathf.Abs(nx);
                bool fill = false;

                // 상단 컵 몸통 (위쪽이 넓고 아래쪽으로 둥글게 좁아지는 형태)
                if (ny >= 0.42f && ny <= 0.90f)
                {
                    float t = Mathf.InverseLerp(0.42f, 0.90f, ny);
                    float halfW = Mathf.Lerp(0.11f, 0.25f, Mathf.Pow(t, 0.45f));
                    if (ax <= halfW) fill = true;
                }
                // 좌우 둥근 손잡이 고리
                if (ny >= 0.52f && ny <= 0.84f && ax >= 0.18f && ax <= 0.42f)
                {
                    float dx = (ax - 0.27f) / 0.13f;
                    float dy = (ny - 0.68f) / 0.14f;
                    float d = dx * dx + dy * dy;
                    if (d <= 1.0f && d >= 0.42f) fill = true;
                }
                // 중앙 기둥(스템)
                if (ny >= 0.22f && ny <= 0.44f && ax <= 0.075f)
                    fill = true;
                // 하단 받침대(2단)
                if (ny >= 0.16f && ny <= 0.24f && ax <= 0.17f)
                    fill = true;
                if (ny >= 0.08f && ny <= 0.16f && ax <= 0.26f)
                    fill = true;

                pixels[y * size + x] = fill ? gold : clear;
            }
        }

        _trophyTexture.SetPixels32(pixels);
        _trophyTexture.Apply(false, true);
        _trophySprite = Sprite.Create(_trophyTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    #endregion
}
