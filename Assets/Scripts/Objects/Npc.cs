using UnityEngine;

/// <summary>보드 위에서 NPC의 이동과 사망 표시를 담당합니다.</summary>
public class Npc : MonoBehaviour
{
    // 원소와 겹칠 때 NPC를 앞에 표시합니다.
    private SpriteRenderer _sprite;

    /// <summary>실행을 시작할 때 배치용 렌더러를 연결합니다.</summary>
    /// <param name="sprite">현재 대여한 NPC의 렌더러입니다.</param>
    internal void Begin(SpriteRenderer sprite)
    {
        _sprite = sprite;
        _sprite.sortingOrder = 3;
    }

    /// <summary>한 칸 이동과 모서리 회전 중 계산된 월드 위치를 표시합니다.</summary>
    /// <param name="position">현재 프레임의 월드 좌표입니다.</param>
    internal void Display(Vector3 position) => transform.position = position;

    /// <summary>복구 직전 붉게 변하면서 사라지게 합니다.</summary>
    /// <param name="progress">0부터 1까지의 사망 연출 진행률입니다.</param>
    internal void Fade(float progress)
    {
        _sprite.color = new Color(1f, 0.35f, 0.35f, 1f - Mathf.Clamp01(progress));
    }
}
