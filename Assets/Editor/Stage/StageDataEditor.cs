using UnityEditor;
using UnityEngine;

/// <summary>전개도와 개별 면에서 스테이지 초기 배치를 편집하고 검사합니다.</summary>
[CustomEditor(typeof(StageData))]
public sealed partial class StageDataEditor : Editor
{
    #region Constants and Fields

    // 한 면에 그릴 격자의 가로와 세로 칸 수입니다.
    private const int _SIZE = StageData.FaceSize;
    // 편집 영역의 표시 방식을 선택하는 탭 이름입니다.
    private static readonly string[] _Modes = { "전개도", "한 면 확대" };
    // 기본 브러시 카탈로그를 찾는 에셋 식별자입니다.
    private const string CatalogGuid = "d134a8a6450ed35914a88d2ac4d83e6a";
    // 브러시를 분류하는 탭 이름입니다.
    private static readonly string[] _groups = { "기본", "장애물", "함정", "아이템" };
    // 점유 종류와 세부 번호에 대응하는 격자 표시 문자입니다.
    private static readonly string[][] _symbols =
    {
        new[] { "" }, new[] { "P" }, new[] { "■" },
        new[] { "불", "물", "흙", "풀", "풍" },
        new[] { "N" }, new[] { "G" },
        new[] { "구", "웅", "화", "침" }, new[] { "빙", "목", "암" }
    };
    // 배치 검사 때 분류별 칸 수를 누적합니다.
    private readonly int[] _counts = new int[_symbols.Length];
    // 브러시 색상 조회에 사용할 프리팹별 렌더러 캐시입니다.
    private readonly System.Collections.Generic.Dictionary<MapObject, SpriteRenderer> _previews = new();
    // 저장된 분류와 브러시 정의를 연결합니다.
    private MapObjectCatalog _catalog;
    // 선택한 배치 도구이며 null이면 지우개입니다.
    private MapObjectDefinition _brush;
    // 현재 브러시 분류 탭의 인덱스입니다.
    private int _group;
    // 다시 그릴 때 기본 브러시가 사용자 선택을 덮어쓰지 않도록 합니다.
    private bool _initialized;

    // 전개도에서 각 면을 배치할 격자 좌표입니다.
    private static readonly Vector2Int[] _Layout =
    {
        new(1, 1), new(3, 1), new(0, 1), new(2, 1), new(1, 0), new(1, 2)
    };

    // Undo를 지원하도록 칸 배열을 직렬화 프로퍼티로 편집합니다.
    private SerializedProperty _cells;
    // 확대 모드에서 편집할 면입니다.
    private FaceType _face;
    // 전개도와 한 면 확대 중 선택한 탭 번호입니다.
    private int _mode;
    // 한 번의 드래그를 묶는 Undo 그룹이며 음수이면 편집 중이 아닙니다.
    private int _undoGroup = -1;
    // 보드가 드래그 입력을 소유하는지 확인할 컨트롤 ID입니다.
    private int _boardId;
    // 칸 기호의 글꼴과 정렬에 사용하는 스타일입니다.
    private GUIStyle _symbolStyle;

    #endregion

    #region Editor Overrides

    /// <summary>스테이지 정보와 브러시, 편집 보드 및 배치 검사를 표시합니다.</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        _cells = serializedObject.FindProperty("_cells");
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_stageName"), new GUIContent("스테이지 이름"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_description"), new GUIContent("설명"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_npcStartDirection"), new GUIContent("NPC 최초 방향"));

        if (_cells.arraySize == StageData.CellCount)
        {
            EditorGUILayout.Space();
            if (!_initialized)
            {
                _catalog = AssetDatabase.LoadAssetAtPath<MapObjectCatalog>(AssetDatabase.GUIDToAssetPath(CatalogGuid));
                if (_catalog) _brush = _catalog.Find(MapObjectType.Player);
                _initialized = true;
            }
            _catalog = (MapObjectCatalog)EditorGUILayout.ObjectField("배치 카탈로그", _catalog,
                typeof(MapObjectCatalog), false);
            if (!_catalog)
            {
                EditorGUILayout.HelpBox("배치용 MapObjectCatalog를 선택하세요.", MessageType.Warning);
                serializedObject.ApplyModifiedProperties();
                return;
            }
            if (!_catalog.Validate(out var error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                serializedObject.ApplyModifiedProperties();
                return;
            }
            DrawPalette();
            if (IsHoleBrush(_brush))
                EditorGUILayout.HelpBox("반대편 빈칸에도 구멍을 배치합니다. 구멍을 지우거나 교체하면 짝도 제거됩니다.", MessageType.Info);
            _mode = GUILayout.Toolbar(_mode, _Modes);
            if (_mode == 1) _face = (FaceType)EditorGUILayout.EnumPopup("편집할 면", _face);

            DrawBoard();
            if (_blockedHoles.Count > 0)
                EditorGUILayout.HelpBox($"구멍 배치 차단 {_blockedHoles.Count}건\n" + string.Join("\n", _blockedHoles.Values),
                    MessageType.Warning);
            EditorGUILayout.LabelField("왼쪽 드래그 배치 · 오른쪽 삭제 · Shift + 클릭 선택", EditorStyles.wordWrappedMiniLabel);
            DrawSummary();
        }
        else EditorGUILayout.HelpBox("스테이지에 150칸이 필요합니다. 원본 데이터를 확인하세요.", MessageType.Error);

        serializedObject.ApplyModifiedProperties();
        if (Application.isPlaying && GUILayout.Button(new GUIContent("플레이 중인 맵에 다시 배치",
            "PlayableCubemap의 테스트 모드가 켜져 있으면 선택한 스테이지로 커스텀 맵 테스트를 시작합니다.")))
        {
            var map = Object.FindFirstObjectByType<PlayableCubemap>();
            if (map)
            {
                if (!map.LoadStage((StageData)target))
                    Debug.LogWarning("재배치에 실패해 현재 맵을 유지합니다. Console의 배치 오류를 확인하세요.", target);
            }
            else Debug.LogWarning("실행 중인 Scene에 PlayableCubemap이 없습니다.");
        }
    }

    #endregion

    #region Private Methods

    /// <summary>분류 탭과 Prefab 색상을 사용해 현재 카탈로그의 브러시를 표시합니다.</summary>
    private void DrawPalette()
    {
        _group = GUILayout.Toolbar(_group, _groups);
        if (_brush && _catalog.Find(_brush.ObjectType, _brush.Subtype) != _brush) _brush = null;
        int columns = Mathf.Clamp((int)((EditorGUIUtility.currentViewWidth - 46f) / 82f), 1, 5);
        int count = 0;
        foreach (var definition in _catalog.Definitions)
        {
            if (GroupOf(definition.ObjectType) != _group) continue;
            if (count % columns == 0) EditorGUILayout.BeginHorizontal();
            Rect button = GUILayoutUtility.GetRect(60f, 26f, GUILayout.ExpandWidth(true));
            if (GUI.Toggle(button, _brush == definition, "   " + definition.DisplayName, "Button"))
                _brush = definition;
            EditorGUI.DrawRect(new Rect(button.x + 5, button.y + 6, 9, 14), PreviewColor(definition));
            if (++count % columns == 0) EditorGUILayout.EndHorizontal();
        }
        if (count % columns != 0) EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("지우개", GUILayout.Width(70))) _brush = null;
        EditorGUILayout.LabelField(_brush ? $"선택한 브러시  ·  {_brush.DisplayName}" : "지우개 선택됨");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space();
    }

    /// <summary>브러시를 표시할 탭 번호를 반환합니다.</summary>
    /// <param name="type">배치할 오브젝트의 분류입니다.</param>
    /// <returns>해당 분류의 브러시 탭 번호입니다.</returns>
    private static int GroupOf(MapObjectType type) => type switch
    {
        MapObjectType.InteractableWall or MapObjectType.StaticWall => 1,
        MapObjectType.Dig => 2,
        MapObjectType.Item => 3,
        _ => 0
    };

    /// <summary>Prefab의 실제 표시 색상을 읽습니다.</summary>
    /// <param name="definition">선택한 카탈로그 정의입니다.</param>
    /// <returns>브러시 미리보기에 적용할 색상입니다.</returns>
    private Color PreviewColor(MapObjectDefinition definition)
    {
        var prefab = definition.Prefab;
        if (!_previews.TryGetValue(prefab, out var renderer) || !renderer)
        {
            renderer = prefab.GetComponent<SpriteRenderer>();
            _previews[prefab] = renderer;
        }
        return renderer ? renderer.color : Color.magenta;
    }

    /// <summary>Inspector 폭에 맞춰 여섯 면 또는 선택한 면의 격자를 그립니다.</summary>
    private void DrawBoard()
    {
        _boardId = GUIUtility.GetControlID(FocusType.Passive);
        if (Event.current.type == EventType.MouseMove) Repaint();
        var single = _mode == 1;
        var columns = single ? 1 : 4;
        var rows = single ? 1 : 3;
        const float gap = 6f;
        const float title = 20f;
        var width = EditorGUIUtility.currentViewWidth - 48f;
        var side = Mathf.Clamp((width - gap * (columns - 1)) / columns, 35f, single ? 330f : 155f);
        var area = GUILayoutUtility.GetRect(0f, rows * (side + title),
            GUILayout.ExpandWidth(true));
        var start = area.center.x - (columns * side + (columns - 1) * gap) / 2f;
        var step = side / _SIZE;
        var hint = "경계 칸에 마우스를 올리면 도착 위치가 표시됩니다.";
        int preview = -1;

        for (var f = 0; f < _Layout.Length; f++)
        {
            var face = (FaceType)f;
            if (single && face != _face) continue;
            var slot = single ? Vector2Int.zero : _Layout[f];
            var left = start + slot.x * (side + gap);
            var top = area.y + slot.y * (side + title);
            GUI.Label(new Rect(left, top, side, title), face.ToString(), EditorStyles.centeredGreyMiniLabel);

            for (var y = 0; y < _SIZE; y++)
            {
                for (var x = 0; x < _SIZE; x++)
                {
                    Rect rect = new(left + x * step, top + title + (_SIZE - 1 - y) * step, step, step);
                    var index = StageData.GetIndex(face, x, y);
                    _cellRects[index] = rect;
                    var hover = rect.Contains(Event.current.mousePosition);
                    if (hover)
                    {
                        var hovered = DefinitionAt(index);
                        hint = DescribeCell(face, x, y) + (hovered ? $"  ·  {hovered.DisplayName}" : "");
                        if (IsHoleBrush(_brush) || IsHole(index))
                        {
                            preview = CubeTopology.GetOppositeIndex(index);
                            hint = $"{CubeTopology.CellLabel(index)} · {CellName(index)}\n반대편 {CubeTopology.CellLabel(preview)} · {CellName(preview)}\n" +
                                (IsHole(preview) ? (IsHole(index) ? "연결 정상" : "기존 구멍과 연결 가능") :
                                    IsEmpty(preview) ? "빈칸 · 자동 배치 가능" : "점유 중 · 구멍 배치 불가");
                        }
                        if (GUI.enabled) HandleBrush(index);
                    }

                    if (Event.current.type != EventType.Repaint) continue;
                    var value = Occupant(index).intValue;
                    EditorGUI.DrawRect(rect, hover ? Color.cyan : Color.black);
                    rect.width -= 1;
                    rect.height -= 1;
                    var definition = value == 0 ? null : DefinitionAt(index);
                    var color = value == 0 ? new Color(0.29f, 0.34f, 0.39f) :
                        definition ? PreviewColor(definition) : Color.magenta;
                    EditorGUI.DrawRect(rect, hover ? Color.Lerp(color, Color.cyan, 0.4f) : color);
                    if (value == 0) continue;
                    _symbolStyle ??= new GUIStyle(EditorStyles.boldLabel)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = Color.white },
                        padding = new RectOffset()
                    };
                    _symbolStyle.fontSize = Mathf.Clamp((int)(step * 0.7f), 7, 16);
                    _symbolStyle.normal.textColor = color.grayscale > 0.55f ? Color.black : Color.white;
                    var symbol = definition && (uint)value < _symbols.Length &&
                        (uint)definition.Subtype < _symbols[value].Length ? _symbols[value][definition.Subtype] : "?";
                    if (value == (int)MapObjectType.Npc)
                        symbol = "N" + "↑→↓←"[serializedObject.FindProperty("_npcStartDirection").intValue & 3];
                    GUI.Label(rect, symbol, _symbolStyle);
                }
            }
        }

        if (preview >= 0 && !single && Event.current.type == EventType.Repaint)
            DrawHoleOutline(preview);

        if (Event.current.rawType == EventType.MouseUp && _undoGroup >= 0)
        {
            Undo.CollapseUndoOperations(_undoGroup);
            _undoGroup = -1;
            if (GUIUtility.hotControl == _boardId) GUIUtility.hotControl = 0;
            Repaint();
        }

        EditorGUILayout.LabelField(hint, EditorStyles.wordWrappedLabel, GUILayout.Height(72));
    }

    /// <summary>칸에 마우스를 올렸을 때 좌표와 인접 면 진입 정보를 만듭니다.</summary>
    /// <param name="face">가리킨 면입니다.</param>
    /// <param name="x">열 번호입니다.</param>
    /// <param name="y">행 번호입니다.</param>
    /// <returns>칸 좌표와 경계 정보를 담은 안내 문구입니다.</returns>
    private static string DescribeCell(FaceType face, int x, int y)
    {
        var text = $"{face} ({x}, {y})";
        switch (x)
        {
            case 0:
                text += DescribeEdge(face, CubeEdge.West, y);
                break;
            case _SIZE - 1:
                text += DescribeEdge(face, CubeEdge.East, y);
                break;
        }

        switch (y)
        {
            case 0:
                text += DescribeEdge(face, CubeEdge.South, x);
                break;
            case _SIZE - 1:
                text += DescribeEdge(face, CubeEdge.North, x);
                break;
        }

        return text;
    }

    /// <summary>한 변을 넘어갔을 때의 도착 칸과 진행 방향을 표시합니다.</summary>
    /// <param name="face">출발 면입니다.</param>
    /// <param name="edge">출발 변입니다.</param>
    /// <param name="offset">변을 따라 센 칸 번호입니다.</param>
    /// <returns>모서리를 넘었을 때의 도착 위치와 방향 설명입니다.</returns>
    private static string DescribeEdge(FaceType face, CubeEdge edge, int offset)
    {
        const string arrows = "↑→↓←";
        var result = CubeTopology.Cross(face, edge, offset);
        return $"\n{arrows[(int)edge]}  {result.Face} ({result.X}, {result.Y})   진행 {arrows[(int)result.Direction]}";
    }

    /// <summary>배치, 지우기, 브러시 선택을 처리하고 한 번에 한 플레이어만 유지합니다.</summary>
    /// <param name="index">편집할 칸의 배열 인덱스입니다.</param>
    private void HandleBrush(int index)
    {
        var input = Event.current;
        if (input.button > 1) return;
        if (input.type == EventType.MouseDown)
        {
            _blockedHoles.Clear();
            _repairResult = null;
            GUI.FocusControl(null);
            if (input.shift && input.button == 0)
            {
                _brush = DefinitionAt(index);
                if (_brush) _group = GroupOf(_brush.ObjectType);
                input.Use();
                return;
            }

            Undo.IncrementCurrentGroup();
            _undoGroup = Undo.GetCurrentGroup();
            GUIUtility.hotControl = _boardId;
        }
        else if (input.type != EventType.MouseDrag || GUIUtility.hotControl != _boardId || _undoGroup < 0) return;

        Paint(index, input.button == 1 ? null : _brush);
        input.Use();
        Repaint();
    }

    /// <summary>선택한 종류와 세부 분류를 함께 저장하고 기존 플레이어 시작점을 정리합니다.</summary>
    /// <param name="index">배치할 칸입니다.</param>
    /// <param name="definition">선택한 브러시입니다. null이면 지웁니다.</param>
    private void Paint(int index, MapObjectDefinition definition)
    {
        if (!PrepareHolePair(index, definition)) return;
        if (definition && definition.ObjectType == MapObjectType.Player)
        {
            for (int i = 0; i < _cells.arraySize; i++)
            {
                if (i == index || Occupant(i).intValue != (int)MapObjectType.Player) continue;
                Occupant(i).intValue = 0;
                Subtype(i).intValue = 0;
            }
        }
        WriteCell(index, definition);
    }

    /// <summary>해당 칸의 세부 종류를 편집할 직렬화 프로퍼티입니다.</summary>
    /// <param name="index">조회할 칸입니다.</param>
    /// <returns>해당 칸의 세부 번호를 편집할 프로퍼티입니다.</returns>
    private SerializedProperty Subtype(int index) =>
        _cells.GetArrayElementAtIndex(index).FindPropertyRelative("_subtype");

    /// <summary>칸에 저장된 분류와 일치하는 카탈로그 정의를 조회합니다.</summary>
    /// <param name="index">조회할 칸입니다.</param>
    /// <returns>해당 칸과 일치하는 정의이며 찾지 못하면 null입니다.</returns>
    private MapObjectDefinition DefinitionAt(int index) =>
        _catalog.Find((MapObjectType)Occupant(index).intValue, Subtype(index).intValue);

    /// <summary>칸의 점유 정보를 Undo가 가능한 직렬화 프로퍼티로 조회합니다.</summary>
    /// <param name="index">조회할 칸의 배열 인덱스입니다.</param>
    /// <returns>점유 종류를 읽고 쓸 프로퍼티입니다.</returns>
    private SerializedProperty Occupant(int index)
        => _cells.GetArrayElementAtIndex(index).FindPropertyRelative("_occupant");

    /// <summary>배치 수를 집계하고 플레이어가 한 명인지 검사합니다.</summary>
    private void DrawSummary()
    {
        System.Array.Clear(_counts, 0, _counts.Length);
        int missing = 0;
        for (int i = 0; i < _cells.arraySize; i++)
        {
            int type = Occupant(i).intValue;
            if ((uint)type >= _counts.Length || (type != 0 && !DefinitionAt(i))) missing++;
            else _counts[type]++;
        }
        EditorGUILayout.LabelField($"플레이어 {_counts[1]}    NPC {_counts[4]}    도착 지점 {_counts[5]}");
        EditorGUILayout.LabelField($"장애물 {_counts[2] + _counts[7]}    함정 {_counts[6]}    아이템 {_counts[3]}    빈칸 {_counts[0]}");
        if (missing > 0) EditorGUILayout.HelpBox($"정의가 없는 칸이 {missing}개 있습니다.", MessageType.Error);
        if (_counts[1] != 1)
            EditorGUILayout.HelpBox("플레이어를 한 명 배치하세요.", MessageType.Warning);
        if (_counts[4] != 1 || _counts[5] != 1)
            EditorGUILayout.HelpBox("NPC를 실행하려면 NPC와 도착 지점을 하나씩 배치하세요.", MessageType.Warning);
        DrawHoleSummary();
    }

    #endregion
}
