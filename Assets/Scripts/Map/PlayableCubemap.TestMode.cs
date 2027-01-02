#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;
using static InteractionPiece;

/// <summary>테스트 전용 단축키, 예제 선택과 IMGUI 표시를 담당합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    /// <summary>일반 씬과 테스트 배치의 입력 및 표시 범위를 구분합니다.</summary>
    private enum TestMode { None, InteractionExample, CustomStage, NpcExample }

    // 일반 씬에서는 기본값을 유지해 테스트 입력과 GUI를 비활성화합니다.
    private TestMode _testMode;

    // 인게임 버튼 위에 디버그 패널이 겹치지 않도록 필요할 때만 표시합니다.
    private bool _showPanel;

    // NPC 예제 페이지를 모드 전환 후에도 유지합니다.
    private int _npcExample;
    // 화면의 예제 번호보다 1 작은 배열 인덱스입니다.
    private int _example;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>숫자키로 모드를 바꾸고 R로 초기화합니다. 예제에서만 페이지 키를 처리합니다.</summary>
    private void ReadTestInput()
    {
        if (Keyboard.current == null) return;
        var keyboard = Keyboard.current;
        if (keyboard.f2Key.wasPressedThisFrame) _showPanel = !_showPanel;
        if (keyboard.pKey.wasPressedThisFrame) { TogglePause(); return; }
        if (keyboard.nKey.wasPressedThisFrame) { RequestNpcStart(); return; }
        if (keyboard.rKey.wasPressedThisFrame) { RestartStage(); return; }
        if (keyboard.tKey.wasPressedThisFrame) { RestoreRun(); return; }
        if (!PlacementActive) return;
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) ShowExample(_example);
        else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) LoadStage(_stage);
        else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) ShowNpcExample(_npcExample);
        else if (_testMode == TestMode.NpcExample)
        {
            if (keyboard.pageDownKey.wasPressedThisFrame) ShowNpcExample(_npcExample + 1);
            else if (keyboard.pageUpKey.wasPressedThisFrame) ShowNpcExample(_npcExample - 1);
        }
        else if (_testMode != TestMode.InteractionExample) return;
        else if (keyboard.pageDownKey.wasPressedThisFrame) ShowExample(_example + 1);
        else if (keyboard.pageUpKey.wasPressedThisFrame) ShowExample(_example - 1);
    }

    /// <summary>테스트 모드 선택 버튼과 현재 배치에 맞는 조작 버튼을 그립니다.</summary>
    private void OnGUI() => DrawGUI();

    /// <summary>기존 모드 선택과 NPC 테스트 조작을 같은 IMGUI 패널에 표시합니다.</summary>
    private void DrawGUI()
    {
        if (_testMode == TestMode.None || _dialogOpen || (_manager && !_showPanel)) return;
        if (_manager)
        {
            GUI.Box(new Rect(8, 114, 460, 25), $"{_manager.CurrentState}   ·   N 시작 / P 정지·재개 / T 복귀 / R 초기화");
        }
        bool original = GUI.enabled;
        GUI.enabled = original && PlacementActive;
        if (GUI.Button(new Rect(8, 8, 165, 25), "1  상호작용 예제")) ShowExample(_example);
        if (GUI.Button(new Rect(173, 8, 165, 25), "2  커스텀 맵")) LoadStage(_stage);
        if (GUI.Button(new Rect(338, 8, 130, 25), "3  NPC 테스트")) ShowNpcExample(_npcExample);
        GUI.enabled = original;
        if (_testMode is TestMode.CustomStage or TestMode.NpcExample)
        {
            DrawNpcPanel();
            return;
        }
        var examples = InteractionExamples.Cases;
        var (first, target, expected) = examples[_example];
        string label = _example switch
        {
            29 => "Water + Fire + Ice",
            30 => "Water + Ice / Fire",
            31 or 32 => "Blocked",
            33 => "Front > Top",
            34 => "Dirt > Goal",
            35 => "Player > Pit",
            _ => $"{(first is Ice or InteractionPiece.Tree or Rock ? "Wind > " : "")}{first} + {target} > {expected}"
        };
        GUI.Box(new Rect(8, 34, 330, 25), $"{_example + 1:00}/{examples.Length}   {label}   [{CurrentFace}]");
        if (GUI.Button(new Rect(8, 60, 110, 25), "< PgUp")) ShowExample(_example - 1);
        if (GUI.Button(new Rect(120, 60, 106, 25), "초기화 (R)")) RestartStage();
        if (GUI.Button(new Rect(228, 60, 110, 25), "PgDn >")) ShowExample(_example + 1);
    }

    #endregion

    #region Private Methods

    /// <summary>진행 중인 이동을 취소하고 앞면에서 예제를 다시 구성합니다.</summary>
    /// <param name="number">0부터 시작하는 인덱스입니다. 양 끝에서 한 칸 넘으면 반대편으로 순환합니다.</param>
    private void ShowExample(int number)
    {
        if (!CanLoadBoard) return;
        int count = InteractionExamples.Cases.Length;
        _example = (number + count) % count;
        _testMode = TestMode.InteractionExample;
        ShowBoard(InteractionExamples.Create(_example), CubeEdge.East);
    }

    #endregion
}
#endif
