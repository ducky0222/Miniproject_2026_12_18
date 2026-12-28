#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>실제 맵 카탈로그와 카메라로 인접면 표시의 크기, 색상과 구독 상태를 검사합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Editor Methods

    /// <summary>기본 표시 설정에서 임시 배치로 검사한 뒤 원래 모드의 배치를 초기화합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/인접면 표시 검증 (배치 초기화)")]
    private static void CheckDisplayMenu() => Debug.Log(VerifyAdjacentDisplay());

    /// <summary>플레이 중인 테스트 맵에서 네 방향을 모두 채워 표시와 회전 복귀를 확인합니다.</summary>
    /// <returns>전부 통과하면 검사한 항목을 반환합니다.</returns>
    public static string VerifyAdjacentDisplay()
    {
        var map = FindTestMap();
        if (!Application.isPlaying || !map || !map.CanAcceptStep || !map._preview ||
            !map.TryGetComponent<AdjacentObjectDisplay>(out var display) || !display.enabled || !Camera.main)
            throw new InvalidOperationException("TestScene_JW에서 인접면 표시를 켜고 배치 단계에서 실행하세요.");

        try
        {
            map.CheckSlots(display, Camera.main);
            return "인접면 20개 표시, 거리별 알파, 화면 범위, 캐릭터, 회전 숨김과 재사용 검증 완료";
        }
        finally
        {
            display.enabled = true;
            map.RestartStage();
        }
    }

    /// <summary>앞면에서 각 줄마다 다른 거리에 장애물을 놓고 실제 렌더러의 결과를 대조합니다.</summary>
    /// <param name="display">현재 맵의 기본 크기와 투명도를 사용하는 표시 컴포넌트입니다.</param>
    /// <param name="camera">맵을 정면에서 표시하는 직교 카메라입니다.</param>
    private void CheckSlots(AdjacentObjectDisplay display, Camera camera)
    {
        var board = new InteractionBoard { Player = 12 };
        var alpha = new[] { 0.70f, 0.55f, 0.40f, 0.30f, 0.20f };
        for (int i = 0; i < StageData.FaceSize; i++)
        {
            board.Cells[StageData.GetIndex(FaceType.Top, i, i)] = InteractionPiece.Fixed;
            board.Cells[StageData.GetIndex(FaceType.Right, i, i)] = InteractionPiece.Fixed;
            board.Cells[StageData.GetIndex(FaceType.Bottom, i, 4 - i)] = InteractionPiece.Fixed;
            board.Cells[StageData.GetIndex(FaceType.Left, 4 - i, i)] = InteractionPiece.Fixed;
        }
        int ice = StageData.GetIndex(FaceType.Top, 1, 1);
        board.Cells[ice] = InteractionPiece.Ice;
        board.Mobile[ice] = true;
        ShowBoard(board, CubeEdge.East);
        var root = transform.Find("AdjacentObjectRoot");
        var slots = root.GetComponentsInChildren<SpriteRenderer>(true);
        if (slots.Length != AdjacentObjectScanner.SlotCount) throw new InvalidOperationException("표시 슬롯 수 오류");
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            var source = AdjacentSource(AdjacentObjects.Hits[i]);
            var expected = source.color;
            expected.a *= alpha[i % StageData.FaceSize];
            var bounds = slot.bounds;
            var min = camera.WorldToViewportPoint(bounds.min);
            var max = camera.WorldToViewportPoint(bounds.max);
            if (!slot.enabled || !slot.gameObject.activeInHierarchy || slot.sprite != source.sprite ||
                slot.color != expected || min.x < 0f || min.y < 0f || max.x > 1f || max.y > 1f ||
                bounds.size.x > 0.801f || bounds.size.y > 0.801f)
                throw new InvalidOperationException($"인접면 슬롯 {i} 크기, 위치 또는 색상 오류");
        }

        var actors = new InteractionBoard { Player = 12 };
        actors.Cells[13] = InteractionPiece.Npc;
        actors.Goals[14] = true;
        ShowBoard(actors, CubeEdge.East);
        foreach (var slot in slots)
            if (slot.enabled) throw new InvalidOperationException("빈 줄에 이전 표시가 남았습니다.");
        _preview.RotateUp();
        if (root.gameObject.activeInHierarchy) throw new InvalidOperationException("회전 중 표시가 남았습니다.");
        _preview.TickPreview(_transition.Duration);
        display.enabled = false;
        if (root.gameObject.activeInHierarchy) throw new InvalidOperationException("구독 해제 중 표시가 남았습니다.");
        display.enabled = true;
        if (root.childCount != slots.Length || !root.gameObject.activeInHierarchy ||
            !slots[12].enabled || slots[12].sprite != _player.GetComponent<SpriteRenderer>().sprite ||
            !slots[13].enabled || slots[13].sprite != _objects[13].Renderer.sprite)
            throw new InvalidOperationException("기존 슬롯에 플레이어와 NPC를 복원하지 못했습니다.");
    }

    #endregion
}
#endif
