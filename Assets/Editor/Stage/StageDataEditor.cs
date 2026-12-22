using UnityEditor;
using UnityEngine;

/// <summary>전개도와 개별 면에서 스테이지 초기 배치를 편집하고 검사합니다.</summary>
[CustomEditor(typeof(StageData))]
public sealed class StageDataEditor : Editor
{
    #region Constants and Fields

    private const int _SIZE = StageData.FaceSize;
    private static readonly string[] _Modes = { "전개도", "한 면 확대" };
    private static readonly string[] _Brushes = { "지우개", "P 플레이어", "W 벽", "B 상자" };
    private static readonly string[] _Symbols = { "", "P", "W", "B" };
    private static readonly Color[] _Colors =
    {
        new(0.31f, 0.36f, 0.4f), new(0.08f, 0.45f, 0.82f),
        new(0.11f, 0.13f, 0.16f), new(0.78f, 0.38f, 0.08f)
    };

    private static readonly Vector2Int[] _Layout =
    {
        new(1, 1), new(3, 1), new(0, 1), new(2, 1), new(1, 0), new(1, 2)
    };

    private SerializedProperty _cells;
    private MapObjectType _brush = MapObjectType.Wall;
    private FaceType _face;
    private int _mode;
    private int _undoGroup = -1;
    private int _boardId;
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

        if (_cells.arraySize == StageData.CellCount)
        {
            EditorGUILayout.Space();
            _brush = (MapObjectType)GUILayout.Toolbar((int)_brush, _Brushes);
            _mode = GUILayout.Toolbar(_mode, _Modes);
            if (_mode == 1) _face = (FaceType)EditorGUILayout.EnumPopup("편집할 면", _face);

            DrawBoard();
            EditorGUILayout.LabelField("왼쪽 드래그 배치 · 오른쪽 삭제 · Shift + 클릭 선택", EditorStyles.wordWrappedMiniLabel);
            DrawSummary();
        }
        else EditorGUILayout.HelpBox("스테이지에 150칸이 필요합니다. 원본 데이터를 확인하세요.", MessageType.Error);

        serializedObject.ApplyModifiedProperties();
    }

    #endregion

    #region Private Methods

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
                    var hover = rect.Contains(Event.current.mousePosition);
                    if (hover)
                    {
                        hint = DescribeCell(face, x, y);
                        if (GUI.enabled) HandleBrush(index);
                    }

                    if (Event.current.type != EventType.Repaint) continue;
                    var value = Occupant(index).intValue;
                    EditorGUI.DrawRect(rect, hover ? Color.cyan : Color.black);
                    rect.width -= 1;
                    rect.height -= 1;
                    EditorGUI.DrawRect(rect, hover ? Color.Lerp(_Colors[value], Color.cyan, 0.4f) : _Colors[value]);
                    if (value == 0) continue;
                    _symbolStyle ??= new GUIStyle(EditorStyles.boldLabel)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = Color.white },
                        padding = new RectOffset()
                    };
                    _symbolStyle.fontSize = Mathf.Clamp((int)(step * 0.7f), 7, 16);
                    GUI.Label(rect, _Symbols[value], _symbolStyle);
                }
            }
        }

        if (Event.current.rawType == EventType.MouseUp && _undoGroup >= 0)
        {
            Undo.CollapseUndoOperations(_undoGroup);
            _undoGroup = -1;
            if (GUIUtility.hotControl == _boardId) GUIUtility.hotControl = 0;
            Repaint();
        }

        EditorGUILayout.LabelField(hint, EditorStyles.wordWrappedLabel, GUILayout.Height(54));
    }

    /// <summary>칸에 마우스를 올렸을 때 좌표와 인접 면 진입 정보를 만듭니다.</summary>
    /// <param name="face">가리킨 면입니다.</param>
    /// <param name="x">열 번호입니다.</param>
    /// <param name="y">행 번호입니다.</param>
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
            GUI.FocusControl(null);
            if (input.shift && input.button == 0)
            {
                _brush = (MapObjectType)Occupant(index).intValue;
                input.Use();
                return;
            }

            Undo.IncrementCurrentGroup();
            _undoGroup = Undo.GetCurrentGroup();
            GUIUtility.hotControl = _boardId;
        }
        else if (input.type != EventType.MouseDrag || GUIUtility.hotControl != _boardId || _undoGroup < 0) return;

        var brush = input.button == 1 ? MapObjectType.None : _brush;
        if (brush == MapObjectType.Player)
        {
            for (var i = 0; i < _cells.arraySize; i++)
            {
                var cell = Occupant(i);
                if (cell.intValue == (int)MapObjectType.Player) cell.intValue = 0;
            }
        }

        Occupant(index).intValue = (int)brush;
        input.Use();
        Repaint();
    }

    /// <summary>칸의 점유 정보를 Undo가 가능한 직렬화 프로퍼티로 조회합니다.</summary>
    /// <param name="index">조회할 칸의 배열 인덱스입니다.</param>
    private SerializedProperty Occupant(int index)
        => _cells.GetArrayElementAtIndex(index).FindPropertyRelative("_occupant");

    /// <summary>배치 수를 집계하고 플레이어가 한 명인지 검사합니다.</summary>
    private void DrawSummary()
    {
        var counts = new int[_Brushes.Length];
        for (var i = 0; i < _cells.arraySize; i++) counts[Occupant(i).intValue]++;

        EditorGUILayout.LabelField($"플레이어 {counts[1]}    벽 {counts[2]}    상자 {counts[3]}    빈칸 {counts[0]}");
        if (counts[1] != 1)
            EditorGUILayout.HelpBox("플레이어를 한 명 배치하세요.", MessageType.Warning);
    }

    #endregion
}
