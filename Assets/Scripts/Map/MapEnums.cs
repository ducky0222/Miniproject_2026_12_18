/// <summary>스테이지 배열에서 각 면을 식별하는 순서입니다.</summary>
public enum FaceType
{
    Front, Back, Left, Right, Top, Bottom
}

/// <summary>바닥 위 한 칸을 점유하는 오브젝트 종류입니다.</summary>
public enum MapObjectType
{
    None, Player, StaticWall, Item, Npc, Goal, Dig, InteractableWall
}

/// <summary>  장애물 오브젝트. NPC의 이동을 제한한다. 아이템과 함정 오브젝트와 상호작용한다. </summary>
public enum InteractableWallType
{
    Ice, Tree, Rock
}

/// <summary> 함정 오브젝트. NPC를 사망상태로 만든다. 아이템과 장애물 오브젝트와 상호작용한다. </summary>
public enum DigType
{
    Hole, Swamp, Caldron, Sworn
}

/// <summary> 아이템 오브젝트. 장애물과 함정의 상태를 변경한다. </summary>
public enum ItemType
{
    Fire, Water, Dirt, Grass, Wind
}
