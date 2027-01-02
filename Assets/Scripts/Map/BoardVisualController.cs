using UnityEngine;
using static InteractionPiece;

/// <summary>한 맵의 점유물과 목표를 풀에서 대여하고 현재 칸의 표시 상태에 맞춥니다.</summary>
internal sealed class BoardVisualController
{
    #region Constants and Fields

    // 면 전환과 밀기 연출도 같은 인스턴스를 추적하도록 맵의 칸 배열을 공유합니다.
    private readonly MapObjectPool _objectPool;
    private readonly Transform[] _faces;
    private readonly MapObject[] _objects;
    private readonly MapObject[] _goals;

    #endregion

    #region Internal Methods

    /// <summary>맵 초기화 시 배치에 필요한 참조만 연결합니다.</summary>
    internal BoardVisualController(MapObjectPool pool, Transform[] faces, MapObject[] objects, MapObject[] goals)
    {
        _objectPool = pool;
        _faces = faces;
        _objects = objects;
        _goals = goals;
    }

    /// <summary>상호작용 칸의 점유물을 카탈로그의 분류와 세부 번호로 변환합니다.</summary>
    /// <param name="p">현재 칸의 점유물입니다.</param>
    /// <returns>표시할 정의이며 빈칸이거나 일치하는 정의가 없으면 null입니다.</returns>
    internal MapObjectDefinition DefinitionFor(InteractionPiece p)
    {
        var catalog = _objectPool.Catalog;
        if (p == Empty) return null;
        if (p == Fixed) return catalog.Find(MapObjectType.StaticWall);
        if (p == InteractionPiece.Npc) return catalog.Find(MapObjectType.Npc);
        if (InteractionBoard.IsItem(p)) return catalog.Find(MapObjectType.Item, p - Fire);
        if (InteractionBoard.IsTrap(p)) return catalog.Find(MapObjectType.Dig, p - Hole);
        return catalog.Find(MapObjectType.InteractableWall, p - Ice);
    }

    /// <summary>연쇄 연출 중에는 최종 판정 대신 현재 화면에 표시할 점유물을 반영합니다.</summary>
    internal void SyncObject(int i, InteractionPiece piece, bool mobile, bool placing, Vector3 position)
    {
        var definition = DefinitionFor(piece);
        if (_objects[i] && _objects[i].Definition != definition)
        {
            _objectPool.Release(_objects[i]);
            _objects[i] = null;
        }
        if (definition)
        {
            if (!_objects[i])
                _objects[i] = _objectPool.Get(definition, _faces[(int)CubeBoard.FaceOf(i)], position);
            var item = _objects[i];
            ResetTransform(item, definition, position);
            if (placing || piece != InteractionPiece.Npc) item.ResetAppearance();
            if (item.Visual) item.Visual.SetMobile(mobile);
            if (piece == InteractionPiece.Puddle && !item.TryGetComponent<PuddleReflectionMask>(out _))
                item.gameObject.AddComponent<PuddleReflectionMask>();
        }
    }

    /// <summary>목표 깃발을 점유물과 독립적으로 대여하고 배치 시 기본 외형을 복원합니다.</summary>
    /// <param name="i">갱신할 칸 번호입니다.</param>
    /// <param name="hasGoal">이 칸이 목표 지점이면 true입니다.</param>
    /// <param name="placing">최초 배치 또는 복구로 클리어 강조를 초기화할지 여부입니다.</param>
    /// <param name="position">해당 면에서의 칸 중심 위치입니다.</param>
    internal void SyncGoal(int i, bool hasGoal, bool placing, Vector3 position)
    {
        var goalDefinition = hasGoal ? _objectPool.Catalog.Find(MapObjectType.Goal) : null;
        if (_goals[i] && _goals[i].Definition != goalDefinition)
        {
            if (_goals[i].TryGetComponent<Goal>(out var oldView)) oldView.ResetVisualState();
            _objectPool.Release(_goals[i]);
            _goals[i] = null;
        }
        if (!goalDefinition) return;

        bool rented = !_goals[i];
        if (rented)
            _goals[i] = _objectPool.Get(goalDefinition, _faces[(int)CubeBoard.FaceOf(i)], position);
        var goal = _goals[i];
        ResetTransform(goal, goalDefinition, position);
        if (placing || rented)
        {
            goal.ResetAppearance();
            if (goal.TryGetComponent<Goal>(out var view)) view.ResetVisualState();
        }
    }

    /// <summary>캐릭터나 점유물과 겹친 목표를 지정된 투명도와 정렬 순서로 표시합니다.</summary>
    internal void SetGoalOverlap(int i, bool overlapped, float alpha)
    {
        var goal = _goals[i];
        if (!goal) return;
        if (goal.TryGetComponent<Goal>(out var view))
            view.SetOverlapped(overlapped, alpha);
        else
        {
            var color = goal.Renderer.color;
            color.a = overlapped ? alpha : 1f;
            goal.Renderer.color = color;
            goal.Renderer.sortingOrder = overlapped ? Goal.OverlapSortingOrder : 0;
        }
    }

    #endregion

    #region Private Methods

    /// <summary>대여 또는 이동한 인스턴스를 칸 중심과 프리팹의 기본 크기로 복원합니다.</summary>
    private static void ResetTransform(MapObject item, MapObjectDefinition definition, Vector3 position)
    {
        item.transform.localPosition = position;
        item.transform.rotation = Quaternion.identity;
        item.transform.localScale = definition.Prefab.transform.localScale;
    }

    #endregion
}
