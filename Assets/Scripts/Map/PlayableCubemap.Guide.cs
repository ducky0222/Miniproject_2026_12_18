using UnityEngine;

/// <summary>이동 안내에 필요한 확정 위치와 화면 상태만 읽기 전용으로 제공합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Properties

    /// <summary>걸음이 확정된 칸입니다. 배치 전에는 -1입니다.</summary>
    internal int GuideCell => _interaction?.Player ?? -1;

    /// <summary>미리보기, 팝업, NPC 실행과 화면 전환 중에는 바닥 안내를 숨깁니다.</summary>
    internal bool GuideVisible => isActiveAndEnabled && PlacementActive && !_pauseMenuOpen &&
        !_viewTransitioning && !IsNpcRestarting && _run == null && (!_preview || !_preview.IsPreviewing);

    /// <summary>이동 중에는 채택된 방향을, 회전과 입력 대기 중에는 현재 입력 방향을 반환합니다.</summary>
    internal Vector2 GuideInput => _pending != null ? StepVector(ScreenDirection) :
        _guideInput ? _guideInput.Direction : Vector2.zero;

    #endregion

    #region Private Fields

    // 스테이지 시작 시 연결해 매 프레임 컴포넌트를 검색하지 않습니다.
    private PlayerMoveInput _guideInput;

    #endregion

    #region Methods

    /// <summary>시작 칸 중앙에 안내를 고정하고 플레이어와 같은 입력을 읽도록 연결합니다.</summary>
    /// <param name="anchor">네 키의 공통 부모입니다.</param>
    internal void BindGuide(Transform anchor)
    {
        _guideInput = _player.GetComponent<PlayerMoveInput>();
        anchor.SetParent(_faces[(int)CurrentFace], false);
        anchor.localPosition = LocalPosition(GuideCell);
    }

    /// <summary>지정한 칸의 현재 화면 기준 월드 중심 좌표를 반환합니다.</summary>
    /// <param name="cellIndex">조회할 보드 칸 인덱스입니다.</param>
    /// <returns>해당 면 루트 기준 월드 좌표입니다.</returns>
    internal Vector3 GetGuideCellWorldPosition(int cellIndex)
    {
        var face = CubeBoard.FaceOf(cellIndex);
        return _faces[(int)face].TransformPoint(LocalPosition(cellIndex));
    }

    /// <summary>현재 확정 보드에 지정한 점유물(흙, 풀 등)이 하나 이상 존재하는지 반환합니다.</summary>
    /// <param name="piece">확인할 보드 점유물 종류입니다.</param>
    /// <returns>보드에 해당 점유물이 있으면 true입니다.</returns>
    internal bool HasGuidePiece(InteractionPiece piece)
    {
        if (_interaction == null) return false;
        var cells = _interaction.Cells;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == piece) return true;
        }
        return false;
    }

    /// <summary>현재 실행 중인 NPC가 한 바퀴를 돌아 같은 경로를 재방문했으면 true입니다.</summary>
    internal bool IsNpcLooping => _run != null && _run.HasCompletedLoop;

    #endregion
}
