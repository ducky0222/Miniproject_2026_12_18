using UnityEngine;

/// <summary>도착한 NPC 아래의 목표 타일을 강조합니다. 재배치 시 원래 색을 복원합니다.</summary>
public class Goal : MonoBehaviour
{
    /// <summary>성공 판정이 확정된 프레임에 한 번 호출합니다.</summary>
    internal void Celebrate() => GetComponent<SpriteRenderer>().color = new Color(1f, 0.84f, 0.25f);
}
