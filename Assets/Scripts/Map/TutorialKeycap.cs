using UnityEngine;

/// <summary>타일 한 칸에서 키의 입체감과 빛, 눌림을 표현합니다.</summary>
public sealed class TutorialKeycap : MonoBehaviour
{
    #region Constants and Fields

    // 위쪽 글자판만 아래로 이동하고 받침은 고정합니다.
    [SerializeField, Tooltip("글자가 그려진 키 윗면")] private SpriteRenderer _top;
    // 고정된 키 측면과 바닥 그림자입니다.
    [SerializeField, Tooltip("키 받침과 그림자")] private SpriteRenderer _base;
    // 눌림과 대기 상태의 밝기를 구별합니다.
    [SerializeField, Tooltip("키 주변의 노란 빛")] private SpriteRenderer _glow;
    // 받침 높이에 맞춰 눌림 깊이를 정합니다.
    [SerializeField, Range(0, 0.09f), Tooltip("키 크기에 대한 눌림 깊이 비율")] private float _depth = 0.08f;

    #endregion

    #region Methods

    /// <summary>키를 처음 만들 때 방향과 글자를 한 번만 연결합니다.</summary>
    /// <param name="letter">방향에 맞는 글자판입니다.</param>
    /// <param name="offset">시작점에서 한 칸 떨어진 위치입니다.</param>
    internal void Setup(Sprite letter, Vector3 offset)
    {
        _top.sprite = letter;
        transform.localPosition = offset;
    }

    /// <summary>시범과 실제 입력에 같은 키 모양을 사용합니다.</summary>
    /// <param name="scale">타일 한 칸 대비 스프라이트 크기입니다.</param>
    /// <param name="alpha">등장과 퇴장에 적용할 불투명도입니다.</param>
    /// <param name="press">0은 대기, 1은 완전히 눌린 상태입니다.</param>
    /// <param name="light">대기 중 빛의 강도입니다.</param>
    internal void Draw(float scale, float alpha, float press, float light)
    {
        transform.localScale = Vector3.one * scale;
        _top.transform.localPosition = Vector3.down * (_depth * press);
        _top.color = new Color(1f, 1f - press * 0.12f, 1f - press * 0.55f, alpha);
        _base.color = new Color(1f, 1f, 1f, alpha);
        _glow.color = new Color(1f, 1f, 1f, alpha * Mathf.Lerp(light, 1f, press));
    }

    #endregion
}
