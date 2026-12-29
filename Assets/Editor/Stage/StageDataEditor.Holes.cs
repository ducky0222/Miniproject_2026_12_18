using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>전개도의 구멍 쌍을 편집하고 반대편의 점유 상태와 복구 가능 여부를 표시합니다.</summary>
public sealed partial class StageDataEditor
{
    // 먼저 그린 면도 강조할 수 있도록 이번 전개도의 칸 영역을 보관합니다.
    private readonly Rect[] _cellRects = new Rect[StageData.CellCount];
    // 한 번의 드래그에서 같은 위치의 충돌을 중복 집계하지 않습니다.
    private readonly Dictionary<int, string> _blockedHoles = new();
    // 검사 결과는 현재 편집 중인 직렬화 값에서 매번 다시 구합니다.
    private readonly List<int> _unpaired = new();
    // 마지막 복구 결과를 다음 브러시 입력까지 요약합니다.
    private string _repairResult;

    /// <summary>실행 취소 뒤에는 이전 편집의 결과 문구를 지웁니다.</summary>
    private void OnEnable() => Undo.undoRedoPerformed += ClearHoleFeedback;

    /// <summary>Inspector가 닫히면 편집 기록 알림을 해제합니다.</summary>
    private void OnDisable() => Undo.undoRedoPerformed -= ClearHoleFeedback;

    /// <summary>새 배치 상태와 무관한 경고 및 복구 안내를 초기화합니다.</summary>
    private void ClearHoleFeedback()
    {
        _blockedHoles.Clear();
        _repairResult = null;
        Repaint();
    }

    /// <summary>다른 함정 브러시는 자동 배치에서 제외합니다.</summary>
    private static bool IsHoleBrush(MapObjectDefinition brush) =>
        brush && brush.ObjectType == MapObjectType.Dig && brush.Subtype == (int)DigType.Hole;

    /// <summary>카탈로그 정의 유무와 관계없이 구멍의 저장값을 확인합니다.</summary>
    private bool IsHole(int index) => Occupant(index).intValue == (int)MapObjectType.Dig &&
        Subtype(index).intValue == (int)DigType.Hole;

    /// <summary>실제로 비어 있는 칸만 자동 배치에 사용합니다.</summary>
    private bool IsEmpty(int index) => Occupant(index).intValue == (int)MapObjectType.None;

    /// <summary>대응 위치의 점유물 이름을 미리보기와 경고에 표시합니다.</summary>
    private string CellName(int index) => IsEmpty(index) ? "빈칸" : DefinitionAt(index)?.DisplayName ?? "정의 없음";

    /// <summary>브러시를 재호출하지 않고 한 칸의 종류와 세부 번호를 함께 변경합니다.</summary>
    private void WriteCell(int index, MapObjectDefinition definition)
    {
        Occupant(index).intValue = definition ? (int)definition.ObjectType : 0;
        Subtype(index).intValue = definition ? definition.Subtype : 0;
    }

    /// <summary>클릭한 칸을 변경하기 전에 반대편을 검사하고 같은 Undo 작업에서 짝을 처리합니다.</summary>
    private bool PrepareHolePair(int index, MapObjectDefinition definition)
    {
        bool adding = IsHoleBrush(definition);
        if (!adding && !IsHole(index)) return true;
        int other = CubeTopology.GetOppositeIndex(index);
        if (adding)
        {
            if (!IsEmpty(other) && !IsHole(other))
            {
                _blockedHoles[index] = $"{CubeTopology.CellLabel(index)} → {CubeTopology.CellLabel(other)} · {CellName(other)} 점유";
                return false;
            }
            if (IsEmpty(other)) WriteCell(other, definition);
        }
        else if (IsHole(other)) WriteCell(other, null);
        return true;
    }

    /// <summary>빈칸은 초록, 기존 구멍은 노랑, 충돌은 빨강 테두리로 구분합니다.</summary>
    private void DrawHoleOutline(int index)
    {
        var r = _cellRects[index];
        var color = IsHole(index) ? Color.yellow : IsEmpty(index) ? Color.green : Color.red;
        const float thickness = 2f;
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
        EditorGUI.DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
        EditorGUI.DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
    }

    /// <summary>정상 쌍과 미연결 위치를 집계하고 빈 반대편만 복구 대상으로 셉니다.</summary>
    private (int total, int pairs, int repairable) InspectHoles()
    {
        _unpaired.Clear();
        int total = 0, repairable = 0;
        for (int i = 0; i < StageData.CellCount; i++)
        {
            if (!IsHole(i)) continue;
            total++;
            int other = CubeTopology.GetOppositeIndex(i);
            if (IsHole(other)) continue;
            _unpaired.Add(i);
            if (IsEmpty(other)) repairable++;
        }
        return (total, (total - _unpaired.Count) / 2, repairable);
    }

    /// <summary>버튼을 눌렀을 때만 비어 있는 대응 칸에 구멍을 추가합니다.</summary>
    private void RepairHoles(MapObjectDefinition hole)
    {
        if (!IsHoleBrush(hole)) return;
        _blockedHoles.Clear();
        foreach (int index in _unpaired)
        {
            int other = CubeTopology.GetOppositeIndex(index);
            if (IsHole(index) && IsEmpty(other)) WriteCell(other, hole);
        }
    }

    /// <summary>배치 오류를 수정할 수 있도록 좌표, 충돌 대상과 복구 가능한 수를 표시합니다.</summary>
    private void DrawHoleSummary()
    {
        var (total, pairs, repairable) = InspectHoles();
        EditorGUILayout.LabelField($"구멍 {total}개    정상 연결 {pairs}쌍    미연결 {_unpaired.Count}개");
        foreach (int index in _unpaired)
        {
            int other = CubeTopology.GetOppositeIndex(index);
            EditorGUILayout.HelpBox($"{CubeTopology.CellLabel(index)} → {CubeTopology.CellLabel(other)} · " +
                (IsEmpty(other) ? "반대편 빈칸" : $"{CellName(other)} 점유 · 직접 수정 필요"), MessageType.Warning);
        }
        if (_repairResult != null) EditorGUILayout.HelpBox(_repairResult, MessageType.Info);
        if (repairable == 0) return;
        var hole = _catalog.Find(MapObjectType.Dig, (int)DigType.Hole);
        using (new EditorGUI.DisabledScope(!hole))
        {
            if (GUILayout.Button($"누락된 반대편 구멍 자동 배치 · 빈칸 {repairable}개"))
            {
                RepairHoles(hole);
                _repairResult = $"빈칸 {repairable}개에 구멍을 추가했습니다. 점유 충돌 {_unpaired.Count - repairable}건은 유지했습니다.";
                Repaint();
            }
        }
    }
}
