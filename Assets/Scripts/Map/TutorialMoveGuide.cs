using System.Collections;
using UnityEngine;
using Utilities;

/// <summary>첫 튜토리얼의 이동, 면 회전, 플레이어 시점 복귀 안내를 순서대로 진행합니다.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayableCubemap))]
public sealed class TutorialMoveGuide : MonoBehaviour
{
    #region Constants and Fields

    // 같은 스테이지를 사용하는 테스트 씬은 제외합니다.
    private const string ScenePath = "Assets/Scenes/MainStream/PlayScene.unity";
    // 이름이 같거나 번호만 같은 다른 에셋을 허용하지 않습니다.
    [SerializeField, Tooltip("PlayScene에서 사용할 01.Tutorial 원본")] private StageData _tutorial;
    // 네 방향에 공통으로 사용하는 입체 키입니다.
    [SerializeField, Tooltip("바닥 표시용 키캡 프리팹")] private TutorialKeycap _prefab;
    // CubeEdge의 시계 방향 순서를 따릅니다.
    [SerializeField, Tooltip("위 W, 오른쪽 D, 아래 S, 왼쪽 A 순서")] private Sprite[] _letters;
    // 그림 주변의 투명 여백을 포함한 크기입니다.
    [SerializeField, Range(0.4f, 1f), Tooltip("타일 대비 빛을 포함한 키 크기")] private float _size = 0.78f;
    // 대기 중의 발광량을 제한합니다.
    [SerializeField, Range(0f, 1f), Tooltip("대기 시 최대 밝기")] private float _brightness = 0.6f;
    // 실제 이동 속도에는 영향을 주지 않습니다.
    [SerializeField, Min(0.1f), Tooltip("자동 시범 재생 배속")] private float _speed = 1f;
    // 첫 이동이 확정된 시점부터 계산합니다.
    [SerializeField, Min(0.01f), Tooltip("이동 후 사라지는 시간(초)")] private float _fadeSeconds = 0.25f;
    // 중앙을 기준으로 한 고정 배치입니다.
    private static readonly Vector3[] Offsets = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
    // 재시작할 때 같은 키를 재사용합니다.
    private readonly TutorialKeycap[] _keys = new TutorialKeycap[4];
    // 실제 로드된 보드의 상태를 읽습니다.
    private PlayableCubemap _map;
    // 면 전환 시 네 키의 표시 여부를 함께 제어합니다.
    private Transform _anchor;
    // 음수이면 가이드가 종료된 상태입니다.
    private int _start = -1;
    // 등장, 시범, 실제 눌림과 퇴장 진행 시간을 구분합니다.
    private float _age, _demo, _press, _fade;
    // 입력이 끊겨도 짧은 눌림을 끝까지 보여 줍니다.
    private int _selected;
    // 이동 확정 후에는 되돌리기로 시작점에 돌아와도 단계를 유지합니다.
    private enum TutorialStep
    {
        Movement, RotationDelay, RotationHint, SpaceHint, Returning,
        UndoDelay, UndoHint, UndoExiting,
        WallHoverHint, WallHoverExiting,
        Completed
    }
    // 클리어 유도(흙 생성 -> 1차 NPC 시작 -> 1바퀴/10초 -> ||+ESC -> 재시작 -> 풀 생성 -> 2차 강화 NPC 시작) 단계입니다.
    private enum ClearStep
    {
        None, WaitFirstStartNpc, NpcRunningWatch, PauseEscHint, PauseEscExiting,
        PopupRestartHint, WaitGrass, FinalStartNpc, Done
    }
    private TutorialStep _step;
    // 벽/오브젝트 호버 안내가 끼어들었을 때 복귀할 이전 단계입니다.
    private TutorialStep _resumeStep;
    private ClearStep _clearStep;
    // 맵 회전과 복귀를 직접 제어하지 않고 기존 컨트롤러의 상태만 읽습니다.
    private CubePreviewController _preview;
    private TutorialRotationGuide _rotation;
    private TutorialUndoGuide _undo;
    private TutorialWallHoverGuide _wallHover;
    private TutorialClearGuide _clearGuide;
    private ObjectHoverTooltip _hoverTooltip;
    // 일시정지를 제외한 첫 이동 이후의 대기 시간입니다.
    [SerializeField, Min(0f), Tooltip("첫 이동 확정 후 회전 버튼 강조까지 대기 시간(초)")]
    private float _rotationGuideDelay = 2f;
    // 플레이어 시점 복귀 후 뒤로가기 안내까지의 대기 시간입니다.
    [SerializeField, Min(0f), Tooltip("플레이어 시점 복귀 후 뒤로가기 버튼·Z키 안내까지 대기 시간(초)")]
    private float _undoGuideDelay = 1f;
    [SerializeField, Min(0f), Tooltip("1차 NPC 출발 후 일시정지(||·ESC) 안내까지의 최대 대기 시간(초)입니다.")]
    private float _npcPauseGuideDelay = 10f;
    [SerializeField, Tooltip("체크하면 대기 시간 전이라도 NPC가 한 바퀴를 돌아 같은 길에 재진입할 때 일시정지 안내를 표시합니다.")]
    private bool _triggerPauseOnLoop = true;
    private Coroutine _delay;
    private float _remaining;
    private float _npcWatchElapsed;
    // 이번 플레이에서 뒤로가기를 이미 한 번 이상 사용했으면 뒤로가기 안내를 생략합니다.
    private bool _undoUsed;
    // 호버 힌트를 이미 띄워봤거나 호버 안내를 완료했으면 다시 띄우지 않습니다.
    private bool _hoverTooltipUsed;
    private bool _hoverGuideDone;
    // 호버 안내가 가리키는 막힌 오브젝트의 보드 칸 인덱스입니다.
    private int _hoverTargetCell = -1;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>맵 초기화 순서에 상관없이 최초 배치와 이후 재시작을 받습니다.</summary>
    private void Awake()
    {
        _map = GetComponent<PlayableCubemap>();
        _preview = GetComponent<CubePreviewController>();
        _rotation = GetComponent<TutorialRotationGuide>();
        _undo = GetComponent<TutorialUndoGuide>();
        _wallHover = GetComponent<TutorialWallHoverGuide>();
        _clearGuide = GetComponent<TutorialClearGuide>();
        _hoverTooltip = FindFirstObjectByType<ObjectHoverTooltip>();
        _map.BoardLoaded += ResetGuide;
        _map.StepUndone += HandleStepUndone;
        _map.BlockedPushStarted += HandleBlockedPushStarted;
        if (_hoverTooltip) _hoverTooltip.TooltipShown += HandleTooltipShown;
        ResetGuide();
    }

    /// <summary>비활성화로 중단된 대기만 남은 시간부터 재개합니다.</summary>
    private void OnEnable()
    {
        if (_step == TutorialStep.RotationDelay && _delay == null)
            _delay = StartCoroutine(WaitForRotationGuide());
        else if (_step == TutorialStep.UndoDelay && _delay == null)
            _delay = StartCoroutine(WaitForUndoGuide());
    }

    /// <summary>컴포넌트가 꺼질 때 면에 남아 있는 키를 숨깁니다.</summary>
    private void OnDisable()
    {
        StopDelay();
        if (_rotation) _rotation.Hide();
        if (_undo) _undo.Hide();
        if (_wallHover) _wallHover.Hide();
        if (_clearGuide) _clearGuide.HideAll();
        if (_anchor) _anchor.gameObject.SetActive(false);
    }

    /// <summary>보드 구독과 동적으로 만든 표시를 해제합니다.</summary>
    private void OnDestroy()
    {
        if (_map)
        {
            _map.BoardLoaded -= ResetGuide;
            _map.StepUndone -= HandleStepUndone;
            _map.BlockedPushStarted -= HandleBlockedPushStarted;
        }
        if (_hoverTooltip) _hoverTooltip.TooltipShown -= HandleTooltipShown;
        if (_anchor) Destroy(_anchor.gameObject);
    }

    /// <summary>이동 처리 후 확정된 위치를 기준으로 입력 표시와 종료를 갱신합니다.</summary>
    private void LateUpdate()
    {
        if (_start < 0) return;
        if (_map.CurrentStage != _tutorial || _map.GuideCell < 0 ||
            (_map.Manager && _map.Manager.CurrentState is GameState.Failure or GameState.Cleared))
        {
            Hide();
            return;
        }

        // 클리어 유도 단계(1차 NPC 시작 -> 1바퀴/10초 -> ||+ESC -> 재시작 -> 풀 생성 -> 2차 강화 NPC 시작)를 우선 갱신합니다.
        bool clearActive = UpdateClearGuide();

        if (_map.IsNpcRunning || _map.IsObserving)
        {
            StopDelay();
            if (_rotation) _rotation.Hide();
            if (_undo) _undo.Hide();
            if (_wallHover) _wallHover.Hide();
            if (_anchor) _anchor.gameObject.SetActive(false);
            return;
        }

        if (_step == TutorialStep.Movement && _map.GuideCell != _start)
        {
            _remaining = _rotationGuideDelay;
            _step = _remaining > 0f ? TutorialStep.RotationDelay : TutorialStep.RotationHint;
            if (_step == TutorialStep.RotationDelay) _delay = StartCoroutine(WaitForRotationGuide());
        }
        if (clearActive)
        {
            if (_rotation) _rotation.Hide();
            if (_undo) _undo.Hide();
            if (_wallHover) _wallHover.Hide();
        }
        else if (_step is TutorialStep.WallHoverHint or TutorialStep.WallHoverExiting)
            UpdateWallHover();
        else if (_step is TutorialStep.RotationDelay or TutorialStep.RotationHint or TutorialStep.SpaceHint or TutorialStep.Returning)
            UpdateRotation();
        else if (_step is TutorialStep.UndoDelay or TutorialStep.UndoHint or TutorialStep.UndoExiting)
            UpdateUndo();
        if (_step == TutorialStep.Completed || clearActive) return;
        bool leaving = _step != TutorialStep.Movement;
        bool visible = _map.GuideVisible && _map.CurrentFace == CubeBoard.FaceOf(_start) &&
            (!leaving || _fade < _fadeSeconds);
        if (_anchor.gameObject.activeSelf != visible) _anchor.gameObject.SetActive(visible);
        if (!visible) return;

        float dt = Time.deltaTime;
        _age += dt;
        if (leaving)
        {
            _fade += dt;
            if (_fade >= _fadeSeconds)
            {
                _anchor.gameObject.SetActive(false);
                return;
            }
        }
        var input = _map.GuideInput;
        if (!leaving && input != Vector2.zero)
        {
            _selected = (int)PlayableCubemap.GetScreenDirection(input);
            _press = 1f;
            _demo = -0.65f;
            _age = Mathf.Max(_age, 0.45f);
        }
        else
        {
            _press = Mathf.MoveTowards(_press, 0f, dt / 0.15f);
            if (_age >= 0.45f && !leaving) _demo += dt * _speed;
        }
        DrawKeys();
    }

    #endregion

    #region Private Methods

    /// <summary>정식 첫 스테이지의 새 배치에서만 네 키를 준비합니다.</summary>
    private void ResetGuide()
    {
        Hide();
        if (gameObject.scene.path != ScenePath || !_tutorial || _tutorial.StageId != "STAGE-01" ||
            _map.CurrentStage != _tutorial || _map.GuideCell < 0 || !_prefab || _letters.Length != 4) return;
        if (!_anchor)
        {
            _anchor = new GameObject("TutorialKeys").transform;
            _anchor.gameObject.SetActive(false);
            for (int i = 0; i < _keys.Length; i++)
            {
                _keys[i] = Instantiate(_prefab, _anchor);
                _keys[i].name = "Key_" + _letters[i].name;
                _keys[i].Setup(_letters[i], Offsets[i]);
            }
        }
        _map.BindGuide(_anchor);
        _start = _map.GuideCell;
        _age = _demo = _press = _fade = 0f;
        _undoUsed = false;
        _hoverTooltipUsed = false;
        _hoverGuideDone = false;
        _hoverTargetCell = -1;
        _resumeStep = TutorialStep.Completed;
        _clearStep = ClearStep.None;
        _npcWatchElapsed = 0f;
        _step = TutorialStep.Movement;
    }

    /// <summary>고정 간격 대기를 재사용하고 팝업이나 일시정지 중 경과한 시간은 제외합니다.</summary>
    private IEnumerator WaitForRotationGuide()
    {
        var wait = Utility.GetWaitForSeconds(0.05f);
        while (_remaining > 0f)
        {
            bool active = _map.CanTickPreview;
            float start = Time.time;
            yield return wait;
            if (active && _map.CanTickPreview) _remaining -= Time.time - start;
        }
        _step = TutorialStep.RotationHint;
        _delay = null;
    }

    /// <summary>플레이어 시점에 복귀한 상태에서만 뒤로가기 안내 대기 시간을 차감합니다.</summary>
    private IEnumerator WaitForUndoGuide()
    {
        var wait = Utility.GetWaitForSeconds(0.05f);
        while (_remaining > 0f)
        {
            bool active = _map.GuideVisible;
            float start = Time.time;
            yield return wait;
            if (active && _map.GuideVisible) _remaining -= Time.time - start;
        }
        _step = _undoUsed ? TutorialStep.Completed : TutorialStep.UndoHint;
        _delay = null;
    }

    /// <summary>유효한 뒤로가기가 실행되면 대기 취소 또는 Z 키캡 퇴장으로 전환합니다.</summary>
    private void HandleStepUndone()
    {
        if (_start < 0) return;
        _undoUsed = true;
        if (_step == TutorialStep.UndoDelay)
            CompleteMainFlow();
        else if (_step == TutorialStep.UndoHint)
            _step = TutorialStep.UndoExiting;
    }

    /// <summary>WASD 첫 이동 이후 못 미는 오브젝트와 부딪히면 최우선으로 호버 힌트 안내를 시작합니다.</summary>
    /// <param name="targetCell">밀려다 실패한 앞칸 오브젝트의 보드 인덱스입니다.</param>
    private void HandleBlockedPushStarted(int targetCell)
    {
        if (_start < 0 || _hoverGuideDone || _hoverTooltipUsed) return;
        if (_step == TutorialStep.Movement)
        {
            // 첫 이동이 확정된 같은 프레임에 벽 밀기가 호출된 경우에도 즉시 회전 대기 전환 후 호버 안내를 우선 진행합니다.
            if (_map.GuideCell == _start) return;
            _remaining = _rotationGuideDelay;
            _step = _remaining > 0f ? TutorialStep.RotationDelay : TutorialStep.RotationHint;
        }
        if (targetCell < 0 || !_wallHover || !_wallHover.isActiveAndEnabled) return;

        if (!_hoverTooltip)
        {
            _hoverTooltip = FindFirstObjectByType<ObjectHoverTooltip>();
            if (_hoverTooltip) _hoverTooltip.TooltipShown += HandleTooltipShown;
        }

        if (_step is TutorialStep.WallHoverHint or TutorialStep.WallHoverExiting)
        {
            if (_step == TutorialStep.WallHoverHint) _hoverTargetCell = targetCell;
            return;
        }

        _resumeStep = _step;
        StopDelay();
        if (_rotation) _rotation.Hide();
        if (_undo) _undo.Hide();
        _hoverTargetCell = targetCell;
        _wallHover.ResetVisuals();
        _step = TutorialStep.WallHoverHint;
    }

    /// <summary>실제 호버 힌트가 1회 표시되면 호버 안내를 완료(또는 사전 생략) 처리합니다.</summary>
    /// <param name="cellIndex">힌트가 표시된 보드 칸 인덱스입니다.</param>
    /// <param name="objectType">힌트가 표시된 오브젝트 종류입니다.</param>
    private void HandleTooltipShown(int cellIndex, MapObjectType objectType)
    {
        if (_start < 0) return;
        _hoverTooltipUsed = true;
        if (_step == TutorialStep.WallHoverHint)
        {
            _hoverGuideDone = true;
            _step = TutorialStep.WallHoverExiting;
        }
    }

    /// <summary>시점 복귀 완료 후 뒤로가기 미사용·이력 존재 시 1초 대기로 전환하고 아니면 기본 흐름을 마칩니다.</summary>
    private void BeginUndoPhaseOrComplete()
    {
        if (_rotation) _rotation.ResetVisuals();
        if (_undoUsed || !_undo || !_undo.isActiveAndEnabled || !_map.CanDisplayUndo)
        {
            CompleteMainFlow();
            return;
        }
        _undo.ResetVisuals();
        _remaining = _undoGuideDelay;
        _step = _remaining > 0f ? TutorialStep.UndoDelay : TutorialStep.UndoHint;
        if (_step == TutorialStep.UndoDelay) _delay = StartCoroutine(WaitForUndoGuide());
    }

    /// <summary>못 미는 오브젝트 호버 안내를 갱신하고 완료 후 중단했던 이전 단계로 복귀합니다.</summary>
    private void UpdateWallHover()
    {
        if (!_wallHover || !_wallHover.isActiveAndEnabled || _hoverTargetCell < 0)
        {
            ResumeFromWallHover();
            return;
        }

        bool visible = _map.GuideVisible && CubeBoard.FaceOf(_hoverTargetCell) == _map.CurrentFace;
        if (_step == TutorialStep.WallHoverHint && !visible)
        {
            _wallHover.Hide();
            return;
        }

        bool userHovering = _hoverTooltip && _hoverTooltip.HoveredCell == _hoverTargetCell;
        var worldPos = _map.GetGuideCellWorldPosition(_hoverTargetCell);
        if (_wallHover.Tick(worldPos, userHovering, exiting: _step == TutorialStep.WallHoverExiting))
            ResumeFromWallHover();
    }

    /// <summary>호버 안내 종료 후 중단해 두었던 기존 단계(회전·뒤로가기·완료)로 복귀합니다.</summary>
    private void ResumeFromWallHover()
    {
        if (_wallHover) _wallHover.ResetVisuals();
        _hoverTargetCell = -1;

        var next = _resumeStep;
        _resumeStep = TutorialStep.Completed;

        if (next == TutorialStep.UndoDelay && (_undoUsed || !_map.CanDisplayUndo))
            next = TutorialStep.Completed;
        else if (next == TutorialStep.UndoHint && (_undoUsed || !_map.CanDisplayUndo))
            next = TutorialStep.Completed;

        _step = next;
        if (_step == TutorialStep.RotationDelay)
            _delay = StartCoroutine(WaitForRotationGuide());
        else if (_step == TutorialStep.UndoDelay)
            _delay = StartCoroutine(WaitForUndoGuide());
        else if (_step == TutorialStep.Completed)
            CompleteMainFlow();
    }

    /// <summary>뒤로가기 안내 단계에서 버튼 반짝임과 Z 키캡 표시·퇴장을 갱신합니다.</summary>
    private void UpdateUndo()
    {
        if (!_undo || !_undo.isActiveAndEnabled)
        {
            CompleteMainFlow();
            return;
        }
        if (_step == TutorialStep.UndoDelay)
        {
            _undo.Hide();
            return;
        }
        if (_step == TutorialStep.UndoHint)
        {
            if (!_map.GuideVisible || !_map.CanDisplayUndo)
            {
                _undo.Hide();
                return;
            }
            _undo.Tick(exiting: false);
            return;
        }
        if (_step == TutorialStep.UndoExiting && _undo.Tick(exiting: true))
            CompleteMainFlow();
    }

    /// <summary>기본 조작 안내 흐름을 완료하되 미완료 호버 트리거는 계속 대기합니다.</summary>
    private void CompleteMainFlow()
    {
        StopDelay();
        _step = TutorialStep.Completed;
        if (_rotation) _rotation.ResetVisuals();
        if (_undo) _undo.ResetVisuals();
        if (_anchor) _anchor.gameObject.SetActive(false);
    }

    /// <summary>조기 회전이나 보드 교체 시 이전 대기가 새 단계를 덮지 않게 합니다.</summary>
    private void StopDelay()
    {
        if (_delay != null) StopCoroutine(_delay);
        _delay = null;
    }

    /// <summary>실제 미리보기 진입과 복귀 예약에 맞춰 안내를 전환합니다.</summary>
    private void UpdateRotation()
    {
        if (!_rotation || !_preview || !_rotation.isActiveAndEnabled || !_preview.isActiveAndEnabled ||
            !_map.CanTickPreview)
        {
            if (_rotation) _rotation.Hide();
            return;
        }
        if (_step is TutorialStep.RotationDelay or TutorialStep.RotationHint && _preview.IsPreviewing)
        {
            StopDelay();
            _fade = _fadeSeconds;
            _rotation.ResetVisuals();
            _step = TutorialStep.SpaceHint;
        }
        if (_step == TutorialStep.RotationHint)
        {
            if (_map.CanRotateView) _rotation.Pulse(_preview);
            else _rotation.Hide();
            return;
        }
        if (_step == TutorialStep.SpaceHint)
        {
            if (_preview.IsReturning) _step = TutorialStep.Returning;
            else if (!_preview.IsPreviewing)
            {
                BeginUndoPhaseOrComplete();
                return;
            }
        }
        if (_step is TutorialStep.SpaceHint or TutorialStep.Returning &&
            _rotation.DrawSpace(_step == TutorialStep.Returning))
        {
            // SPACE 퇴장이 끝났더라도 아직 복귀 회전 중이면 완료 후 Undo 대기(1초)를 시작합니다.
            if (!_preview.IsPreviewing) BeginUndoPhaseOrComplete();
        }
    }

    /// <summary>흙·풀 상호작용과 NPC 실행/일시정지에 맞춰 클리어 유도 4단계를 갱신합니다.</summary>
    /// <returns>클리어 유도 강조가 현재 활성화되어 기존 기본 안내를 양보해야 하면 true입니다.</returns>
    private bool UpdateClearGuide()
    {
        if (!_clearGuide || !_clearGuide.isActiveAndEnabled || _clearStep == ClearStep.Done)
            return false;

        bool hasGrass = _map.HasGuidePiece(InteractionPiece.Grass);
        bool hasDirt = _map.HasGuidePiece(InteractionPiece.Dirt);

        // 언제든 배치 중 풀이 만들어지면 최종 강화 NPC 시작 단계로 즉시 진입합니다.
        if (hasGrass && !_map.IsNpcRunning && !_map.IsObserving && _clearStep != ClearStep.FinalStartNpc)
        {
            _clearGuide.ResetVisuals();
            _clearStep = ClearStep.FinalStartNpc;
        }

        switch (_clearStep)
        {
            case ClearStep.None:
                if (hasDirt && !_map.IsNpcRunning && !_map.IsObserving)
                {
                    _clearGuide.ResetVisuals();
                    _clearStep = ClearStep.WaitFirstStartNpc;
                    goto case ClearStep.WaitFirstStartNpc;
                }
                return false;

            case ClearStep.WaitFirstStartNpc:
                if (_map.IsNpcRunning)
                {
                    _clearGuide.ResetVisuals();
                    _npcWatchElapsed = 0f;
                    _clearStep = ClearStep.NpcRunningWatch;
                    return true;
                }
                if (!hasDirt)
                {
                    _clearGuide.HideAll();
                    _clearStep = ClearStep.None;
                    return false;
                }
                if (_map.GuideVisible) _clearGuide.TickStartNpc(enhanced: false);
                else _clearGuide.HideStartNpc();
                return _map.GuideVisible;

            case ClearStep.NpcRunningWatch:
                if (_map.IsObserving)
                {
                    _clearGuide.ResetVisuals();
                    _clearStep = ClearStep.PopupRestartHint;
                    _clearGuide.TickPopupRestart();
                    return true;
                }
                if (!_map.IsNpcRunning)
                {
                    _clearGuide.HideAll();
                    _clearStep = ClearStep.WaitGrass;
                    return false;
                }
                _npcWatchElapsed += Time.deltaTime;
                if ((_triggerPauseOnLoop && _map.IsNpcLooping) || _npcWatchElapsed >= _npcPauseGuideDelay)
                {
                    _clearGuide.ResetVisuals();
                    _clearStep = ClearStep.PauseEscHint;
                    _clearGuide.TickPauseAndEsc(exiting: false);
                }
                return true;

            case ClearStep.PauseEscHint:
                if (_map.IsObserving)
                {
                    _clearStep = ClearStep.PauseEscExiting;
                    _clearGuide.TickPauseAndEsc(exiting: true);
                    _clearGuide.TickPopupRestart();
                    return true;
                }
                if (!_map.IsNpcRunning)
                {
                    _clearGuide.HideAll();
                    _clearStep = ClearStep.WaitGrass;
                    return false;
                }
                _clearGuide.TickPauseAndEsc(exiting: false);
                return true;

            case ClearStep.PauseEscExiting:
                bool escDone = _clearGuide.TickPauseAndEsc(exiting: true);
                if (_map.IsObserving) _clearGuide.TickPopupRestart();
                else _clearGuide.HidePopupRestart();

                if (escDone)
                    _clearStep = _map.IsObserving ? ClearStep.PopupRestartHint : ClearStep.WaitGrass;
                return true;

            case ClearStep.PopupRestartHint:
                if (_map.IsObserving)
                {
                    _clearGuide.TickPopupRestart();
                    return true;
                }
                if (_map.IsNpcRunning)
                {
                    // 팝업에서 '계속하기'를 누르면 다시 일시정지 안내를 표시합니다.
                    _clearGuide.ResetVisuals();
                    _clearStep = ClearStep.PauseEscHint;
                    return true;
                }
                // 재시작으로 Placement에 복귀 완료 -> 풀 생성 대기
                _clearGuide.HideAll();
                _clearStep = ClearStep.WaitGrass;
                return false;

            case ClearStep.WaitGrass:
                _clearGuide.HideAll();
                return false;

            case ClearStep.FinalStartNpc:
                if (_map.IsNpcRunning)
                {
                    _clearGuide.HideAll();
                    _clearStep = ClearStep.Done;
                    return false;
                }
                if (!hasGrass)
                {
                    _clearGuide.HideAll();
                    _clearStep = ClearStep.WaitGrass;
                    return false;
                }
                if (_map.GuideVisible) _clearGuide.TickStartNpc(enhanced: true);
                else _clearGuide.HideStartNpc();
                return _map.GuideVisible;

            default:
                return false;
        }
    }

    /// <summary>다음 배치 알림이 올 때까지 모든 안내를 완전 종료합니다.</summary>
    private void Hide()
    {
        StopDelay();
        _step = TutorialStep.Completed;
        _resumeStep = TutorialStep.Completed;
        _clearStep = ClearStep.Done;
        _hoverTargetCell = -1;
        if (_rotation) _rotation.ResetVisuals();
        if (_undo) _undo.ResetVisuals();
        if (_wallHover) _wallHover.ResetVisuals();
        if (_clearGuide) _clearGuide.ResetVisuals();
        _start = -1;
        if (_anchor) _anchor.gameObject.SetActive(false);
    }

    /// <summary>시계 방향 시범과 실제 입력의 우선순위를 반영해 그립니다.</summary>
    private void DrawKeys()
    {
        float opacity = 1f - Mathf.SmoothStep(0f, 1f, _fade / _fadeSeconds);
        for (int i = 0; i < _keys.Length; i++)
        {
            float t = Mathf.Clamp01((_age - i * 0.05f) / 0.3f);
            float pop = t < 0.7f ? Mathf.SmoothStep(0f, 1.1f, t / 0.7f) :
                Mathf.SmoothStep(1.1f, 1f, (t - 0.7f) / 0.3f);
            float phase = _demo % 3.28f - i * 0.57f;
            float press = _selected == i ? _press : 0f;
            if (_step == TutorialStep.Movement && _age >= 0.45f && phase >= 0f && phase < 0.37f)
                press = Mathf.Min(Mathf.Clamp01(phase / 0.1f), Mathf.Clamp01((0.37f - phase) / 0.15f));
            float light = _brightness * (0.6f + 0.4f * Mathf.Sin(_age * 4f - i));
            _keys[i].Draw(_size * pop * Mathf.Lerp(0.7f, 1f, opacity), t * opacity, press, light);
        }
    }

    #endregion
}
