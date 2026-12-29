using System;
using UnityEditor;
using UnityEngine;

/// <summary>원본 에셋과 분리한 편집 데이터에서 구멍 브러시와 복구 동작을 검사합니다.</summary>
public sealed partial class StageDataEditor
{
    /// <summary>편집 모드의 임시 스테이지에만 배치하고 검사 후 제거합니다.</summary>
    [MenuItem("Tools/Test JW/구멍 배치 검증")]
    private static void CheckHoleMenu() => Debug.Log(VerifyHoleBrush());

    /// <summary>드래그 단위 실행 취소, 대응 칸 보호와 저장 후 복원을 검사합니다.</summary>
    public static string VerifyHoleBrush()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서 검사하세요.");
        var stage = CreateInstance<StageData>();
        var editor = (StageDataEditor)CreateEditor(stage, typeof(StageDataEditor));
        try
        {
            editor._catalog = AssetDatabase.LoadAssetAtPath<MapObjectCatalog>(AssetDatabase.GUIDToAssetPath(CatalogGuid));
            editor._cells = editor.serializedObject.FindProperty("_cells");
            editor.CheckHoleEdits(stage);
            return "구멍 양방향 배치, 삭제·교체, 점유 보호, 빈칸 복구, Undo·Redo 및 저장 후 재열기 통과";
        }
        finally
        {
            Undo.ClearUndo(stage);
            DestroyImmediate(editor);
            DestroyImmediate(stage);
        }
    }

    /// <summary>동일한 브러시 경로로 연속 배치 후 각 작업의 영향을 비교합니다.</summary>
    private void CheckHoleEdits(StageData stage)
    {
        var hole = _catalog.Find(MapObjectType.Dig, (int)DigType.Hole);
        var fire = _catalog.Find(MapObjectType.Item, (int)ItemType.Fire);
        Check(hole && fire, "카탈로그");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Paint(7, hole);
        Check(serializedObject.ApplyModifiedProperties(), "첫 구멍 배치");
        Paint(37, hole);
        Check(serializedObject.ApplyModifiedProperties(), "반대 면에서 배치");
        Undo.FlushUndoRecordObjects();
        Undo.CollapseUndoOperations(group);
        Check(IsHole(7) && IsHole(32) && IsHole(12) && IsHole(37), "양방향 자동 연결");
        Undo.PerformUndo();
        serializedObject.Update();
        Check(InspectHoles().total == 0, "연속 배치 실행 취소");
        Undo.PerformRedo();
        serializedObject.Update();
        Check(InspectHoles() == (4, 2, 0), "연속 배치 다시 실행");
        Paint(32, null);
        Check(IsEmpty(7) && IsEmpty(32) && IsHole(12) && IsHole(37), "다른 쌍 유지");
        Paint(12, fire);
        Check(IsEmpty(37) && DefinitionAt(12) == fire, "구멍 교체");
        foreach (var occupied in _catalog.Definitions)
        {
            if (IsHoleBrush(occupied) || occupied.ObjectType == MapObjectType.None) continue;
            WriteCell(37, occupied);
            Paint(12, hole);
            Check(DefinitionAt(12) == fire && DefinitionAt(37) == occupied, "점유물 보호");
        }
        WriteCell(37, hole);
        WriteCell(70, hole);
        Check(InspectHoles() == (2, 0, 1), "누락과 충돌 구분");
        RepairHoles(hole);
        Check(InspectHoles() == (3, 1, 0) && DefinitionAt(12) == fire && IsHole(99), "빈칸만 복구");
        Paint(37, null);
        Check(DefinitionAt(12) == fire, "미연결 구멍 삭제 시 반대편 보호");
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        CheckHoleSerialization(stage);

        void Check(bool valid, string reason)
        {
            if (!valid) throw new InvalidOperationException($"구멍 배치 검사 실패 · {reason}");
        }
    }

    /// <summary>Unity 직렬화 파일로 임시 저장하고 다시 읽은 뒤 모든 칸을 비교합니다.</summary>
    private static void CheckHoleSerialization(StageData stage)
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"HoleCheck_{Guid.NewGuid():N}.asset");
        UnityEngine.Object[] loaded = null;
        try
        {
            UnityEditorInternal.InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[] { stage }, path, true);
            loaded = UnityEditorInternal.InternalEditorUtility.LoadSerializedFileAndForget(path);
            if (loaded.Length != 1 || loaded[0] is not StageData copy || !copy.HasValidSize)
                throw new InvalidOperationException("임시 스테이지 재열기 실패");
            for (int i = 0; i < StageData.CellCount; i++)
                if (!stage.GetCell(i).Equals(copy.GetCell(i)))
                    throw new InvalidOperationException($"저장 후 칸 변경 · {i}");
        }
        finally
        {
            if (loaded != null)
                foreach (var item in loaded) DestroyImmediate(item);
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }
    }
}
