#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>실제 맵과 회전 버튼 UI로 Goal·NPC 화살표 삼각형 테두리의 단독·반반 분할 표시를 검사합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    /// <summary>기본 표시 설정에서 임시 배치로 화살표 테두리를 검사한 뒤 원래 모드의 배치를 초기화합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/인접면 표시 검증 (배치 초기화)")]
    private static void CheckDisplayMenu() => Debug.Log(VerifyAdjacentDisplay());

    /// <summary>플레이 중인 테스트 맵에서 단독, 반반 분할, 뒷면 반투명과 회전 복귀를 확인합니다.</summary>
    /// <returns>전부 통과하면 검사한 항목을 반환합니다.</returns>
    public static string VerifyAdjacentDisplay()
    {
        var map = FindTestMap();
        if (!Application.isPlaying || !map || !map.CanAcceptStep || !map._preview ||
            !map.TryGetComponent<AdjacentObjectDisplay>(out var display) || !display.enabled)
            throw new InvalidOperationException("TestScene_JW에서 화살표 테두리 표시를 켜고 배치 단계에서 실행하세요.");

        try
        {
            map.CheckArrowBorders(display);
            return "화살표 삼각형 테두리 단독·반반 분할, 하얀 NPC/주황 Goal 색상, 뒷면 반투명, 회전 숨김과 재사용 검증 완료";
        }
        finally
        {
            display.enabled = true;
            map.RestartStage();
        }
    }

    /// <summary>현재 면, 단독 방향, 동일 방향 반반 분할, 뒷면 및 혼합 방향에서 UI 테두리 상태를 대조합니다.</summary>
    /// <param name="display">현재 맵의 화살표 테두리 표시 컴포넌트입니다.</param>
    private void CheckArrowBorders(AdjacentObjectDisplay display)
    {
        var upButton = _preview.GetRotationButton(CubeEdge.North);
        if (!upButton || !upButton.transform.parent)
            throw new InvalidOperationException("회전 버튼을 찾을 수 없습니다.");
        var root = upButton.transform.parent.Find("RotationButtonBorderRoot");
        if (!root) throw new InvalidOperationException("RotationButtonBorderRoot를 찾을 수 없습니다.");
        if (root.GetSiblingIndex() != 0)
            throw new InvalidOperationException("테두리 루트가 회전 버튼 뒤에 배치되지 않았습니다.");

        Image BorderImage(CubeEdge edge, string child) =>
            root.Find($"{edge}Border").Find(child).GetComponent<Image>();

        using var settings = new UnityEditor.SerializedObject(display);
        var goalColor = settings.FindProperty("_goalBorderColor").colorValue;
        var npcColor = settings.FindProperty("_npcBorderColor").colorValue;
        float oppositeAlpha = settings.FindProperty("_oppositeAlpha").floatValue;

        // 0. 모든 테두리 이미지는 버튼 클릭을 방해하지 않도록 raycastTarget이 꺼져 있어야 합니다.
        foreach (var img in root.GetComponentsInChildren<Image>(true))
            if (img.raycastTarget) throw new InvalidOperationException($"테두리 raycastTarget 활성 오류 · {img.name}");

        // 1. 같은 면(Front)에 Goal과 NPC가 모두 있으면 숨겨야 합니다.
        var sameFace = new InteractionBoard { Player = StageData.GetIndex(FaceType.Front, 2, 2) };
        sameFace.Goals[StageData.GetIndex(FaceType.Front, 0, 0)] = true;
        sameFace.Cells[StageData.GetIndex(FaceType.Front, 4, 4)] = InteractionPiece.Npc;
        ShowBoard(sameFace, CubeEdge.East);
        if (root.gameObject.activeInHierarchy)
            throw new InvalidOperationException("현재 면에 모두 보이는데 화살표 테두리가 활성화되었습니다.");

        // 2. 서로 다른 인접면(Goal: Right, NPC: Top)에서는 각 방향에 단독 전체 테두리(fillAmount=1)로 표시됩니다.
        var separate = new InteractionBoard { Player = StageData.GetIndex(FaceType.Front, 2, 2) };
        separate.Goals[StageData.GetIndex(FaceType.Right, 1, 1)] = true;
        separate.Cells[StageData.GetIndex(FaceType.Top, 3, 3)] = InteractionPiece.Npc;
        ShowBoard(separate, CubeEdge.East);
        var eastGoal = BorderImage(CubeEdge.East, "GoalBorder");
        var eastNpc = BorderImage(CubeEdge.East, "NpcBorder");
        var northGoal = BorderImage(CubeEdge.North, "GoalBorder");
        var northNpc = BorderImage(CubeEdge.North, "NpcBorder");
        if (!eastGoal.enabled || eastNpc.enabled || !Mathf.Approximately(eastGoal.fillAmount, 1f) ||
            eastGoal.color != goalColor)
            throw new InvalidOperationException("단독 Goal 테두리 표시 오류");
        if (!northNpc.enabled || northGoal.enabled || !Mathf.Approximately(northNpc.fillAmount, 1f) ||
            northNpc.color != npcColor)
            throw new InvalidOperationException("단독 NPC(하얀색) 테두리 표시 오류");

        // 3. 같은 인접면(Top)에 Goal과 NPC가 모두 있으면 상단 화살표 테두리가 반반(0.5/0.5) + 중앙 구분선으로 표시됩니다.
        var sameDirection = new InteractionBoard { Player = StageData.GetIndex(FaceType.Front, 2, 2) };
        sameDirection.Goals[StageData.GetIndex(FaceType.Top, 1, 1)] = true;
        sameDirection.Cells[StageData.GetIndex(FaceType.Top, 3, 3)] = InteractionPiece.Npc;
        ShowBoard(sameDirection, CubeEdge.East);
        var northSeam = BorderImage(CubeEdge.North, "SplitSeam");
        if (!northGoal.enabled || !northNpc.enabled || !northSeam.enabled ||
            !Mathf.Approximately(northGoal.fillAmount, 0.5f) ||
            !Mathf.Approximately(northNpc.fillAmount, 0.5f) ||
            northGoal.fillOrigin != (int)Image.OriginHorizontal.Left ||
            northNpc.fillOrigin != (int)Image.OriginHorizontal.Right)
            throw new InvalidOperationException("동일 방향 Goal/NPC 반반 분할 테두리 오류");

        // 4. 같은 방향에 인접면(Goal: Top)과 뒷면(NPC: Back 북쪽 끝)이 겹치면 각각 불투명(1.0) / 반투명(_oppositeAlpha)으로 표시됩니다.
        var mixed = new InteractionBoard { Player = StageData.GetIndex(FaceType.Front, 2, 2) };
        mixed.Goals[StageData.GetIndex(FaceType.Top, 2, 2)] = true;
        mixed.Cells[StageData.GetIndex(FaceType.Back, 2, 4)] = InteractionPiece.Npc;
        ShowBoard(mixed, CubeEdge.East);
        if (!northGoal.enabled || !northNpc.enabled ||
            !Mathf.Approximately(northGoal.fillAmount, 0.5f) ||
            !Mathf.Approximately(northNpc.fillAmount, 0.5f) ||
            !Mathf.Approximately(northGoal.color.a, 1f) ||
            !Mathf.Approximately(northNpc.color.a, oppositeAlpha))
            throw new InvalidOperationException("인접면+뒷면 혼합 반반 분할 투명도 오류");

        // 5. 회전 중 숨김 및 컴포넌트 비활성/재활성 복구 검증
        _preview.RotateUp();
        if (root.gameObject.activeInHierarchy) throw new InvalidOperationException("회전 중 화살표 테두리가 남았습니다.");
        _preview.TickPreview(_transition.Duration);
        display.enabled = false;
        if (root.gameObject.activeInHierarchy) throw new InvalidOperationException("비활성화 중 화살표 테두리가 남았습니다.");
        display.enabled = true;
        if (!root.gameObject.activeInHierarchy)
            throw new InvalidOperationException("컴포넌트 재활성화 후 화살표 테두리를 복원하지 못했습니다.");
    }

    #endregion
}
#endif
