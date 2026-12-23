using UnityEngine;
using UnityEngine.InputSystem;
using static InteractionPiece;

/// <summary>상호작용 예제의 선택, 밀기 연출과 확정된 보드의 화면 반영을 담당합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    /// <summary>일반 씬과 테스트 배치의 입력 및 표시 범위를 구분합니다.</summary>
    private enum TestMode { None, InteractionExample, CustomStage, NpcExample }

    // 일반 씬에서는 기본값을 유지해 테스트 입력과 GUI를 비활성화합니다.
    private TestMode _testMode;

    // 현재 확정된 상호작용 보드이며 일반 스테이지에서는 null입니다.
    private InteractionBoard _interaction;
    // 걸음이 끝나면 적용할 다음 보드입니다. 적용하거나 이동을 취소하면 비웁니다.
    private InteractionBoard _pending;
    // 화면의 예제 번호보다 1 작은 배열 인덱스입니다.
    private int _example;

    #endregion

    #region MonoBehaviour Methods

    /// <summary>숫자키로 모드를 바꾸고 R로 초기화합니다. 예제에서만 페이지 키를 처리합니다.</summary>
    private void Update()
    {
        if (_run != null && Time.deltaTime > 0f) TickNpc(Time.deltaTime);
        if (_testMode == TestMode.None || Keyboard.current == null) return;
        var keyboard = Keyboard.current;
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) ShowExample(_example);
        else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) LoadStage(_stage);
        else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) ShowNpcExample(_npcExample);
        else if (keyboard.rKey.wasPressedThisFrame) RestartStage();
        else if (keyboard.spaceKey.wasPressedThisFrame) StartNpc();
        else if (keyboard.tKey.wasPressedThisFrame) RestoreRun();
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
        if (_testMode == TestMode.None) return;
        if (GUI.Button(new Rect(8, 8, 165, 25), "1  상호작용 예제")) ShowExample(_example);
        if (GUI.Button(new Rect(173, 8, 165, 25), "2  커스텀 맵")) LoadStage(_stage);
        if (GUI.Button(new Rect(338, 8, 130, 25), "3  NPC 테스트")) ShowNpcExample(_npcExample);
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
        int count = InteractionExamples.Cases.Length;
        _example = (number + count) % count;
        ShowBoard(TestMode.InteractionExample, InteractionExamples.Create(_example));
    }

    /// <summary>이전 걸음을 취소하고 새 배치의 시작 면을 표시합니다.</summary>
    /// <param name="mode">예제 또는 커스텀 맵 모드입니다.</param>
    /// <param name="state">화면에 반영할 독립적인 보드입니다.</param>
    private void ShowBoard(TestMode mode, InteractionBoard state)
    {
        ResetPlacement();
        _testMode = mode;
        CurrentFace = CubeBoard.FaceOf(state.Player);
        _faces[(int)CurrentFace].gameObject.SetActive(true);
        ApplyInteraction(state);
    }

    /// <summary>일반 맵과 테스트 맵의 재배치 전에 이동과 면 회전을 취소합니다.</summary>
    private void ResetPlacement()
    {
        EndRun();
        _player.CancelMapStep();
        _interaction = _pending = null;
        _transition.ResetStage();
        _orientation = default;
        _plan = default;
        _entered = false;
        foreach (var face in _faces)
        {
            face.gameObject.SetActive(false);
            face.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            face.localScale = Vector3.one;
        }
    }

    /// <summary>현재 면에서 밀리는 물체를 같은 진행률로 이동시킵니다.</summary>
    /// <param name="progress">출발점에서 한 칸까지의 보간 비율입니다.</param>
    private void AnimatePush(float progress)
    {
        if (_pending == null) return;
        foreach (int index in _pending.Pushed)
        {
            if (CubeBoard.FaceOf(index) != CurrentFace) continue;
            var start = _faces[(int)CurrentFace].TransformPoint(LocalPosition(index));
            _objects[index].transform.position = start + _offset * progress;
        }
    }

    /// <summary>상호작용 칸을 카탈로그의 분류와 세부 번호로 변환합니다.</summary>
    /// <param name="p">현재 칸의 점유물입니다.</param>
    /// <param name="goal">빈칸일 때 목표 지점을 표시할지 결정합니다.</param>
    /// <returns>표시할 정의이며 표시 대상이나 일치하는 정의가 없으면 null입니다.</returns>
    private MapObjectDefinition DefinitionFor(InteractionPiece p, bool goal)
    {
        var catalog = _objectPool.Catalog;
        if (p == Empty) return goal ? catalog.Find(MapObjectType.Goal) : null;
        if (p == Fixed) return catalog.Find(MapObjectType.StaticWall);
        if (p == InteractionPiece.Npc) return catalog.Find(MapObjectType.Npc);
        if (InteractionBoard.IsItem(p)) return catalog.Find(MapObjectType.Item, p - Fire);
        if (InteractionBoard.IsTrap(p)) return catalog.Find(MapObjectType.Dig, p - Hole);
        return catalog.Find(MapObjectType.InteractableWall, p - Ice);
    }

    /// <summary>보드를 확정하고 면, 풀 인스턴스와 플레이어 위치를 동기화합니다.</summary>
    /// <param name="state">새로 선택한 배치 또는 이동이 완료된 보드입니다.</param>
    private void ApplyInteraction(InteractionBoard state)
    {
        _interaction = state;
        FindActors(state);
        var face = CubeBoard.FaceOf(state.Player);
        if (face != CurrentFace)
        {
            _faces[(int)CurrentFace].gameObject.SetActive(false);
            CurrentFace = face;
            _faces[(int)face].gameObject.SetActive(true);
            _orientation = default;
            _faces[(int)face].localRotation = Quaternion.identity;
        }
        for (int i = 0; i < state.Cells.Length; i++)
        {
            var definition = DefinitionFor(state.Cells[i], state.Goals[i]);
            if (_objects[i] && _objects[i].Definition != definition)
            {
                _objectPool.Release(_objects[i]);
                _objects[i] = null;
            }
            if (definition)
            {
                if (!_objects[i])
                    _objects[i] = _objectPool.Get(definition, _faces[(int)CubeBoard.FaceOf(i)], LocalPosition(i));
                var item = _objects[i];
                item.transform.localPosition = LocalPosition(i);
                item.transform.rotation = Quaternion.identity;
                item.ResetAppearance();
                if (state.Mobile[i]) item.Renderer.color = new Color(0.55f, 1f, 0.75f);
            }
            _transition.Register(i, _tiles[i], _objects[i] ? _objects[i].Renderer : null);
        }
        _player.transform.position = _faces[(int)face].TransformPoint(LocalPosition(state.Player));
        if (_testMode == TestMode.InteractionExample && state.Pushed.Count > 0)
            Debug.Log($"상호작용 테스트 {_example + 1}번 밀기 완료. 이동한 오브젝트 {state.Pushed.Count}개", this);
    }

    #endregion
}
