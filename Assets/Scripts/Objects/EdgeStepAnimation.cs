using UnityEngine;

/// <summary>면을 건너는 한 걸음 동안 이동 진행률로 걷기 또는 밀기 클립의 재생 위치를 정합니다.</summary>
internal sealed class EdgeStepAnimation
{
    // 매 프레임 상태 이름을 만들지 않도록 화면 방향 순서로 미리 계산합니다.
    private static readonly int[] Walk = StateHashes("Walk");
    private static readonly int[] Push = StateHashes("Push");
    private Animator _active;
    private float _originalSpeed;

    private static int[] StateHashes(string action)
    {
        const string directions = "DLRU";
        var hashes = new int[directions.Length];
        for (int i = 0; i < hashes.Length; i++)
            hashes[i] = Animator.StringToHash($"Base Layer.{action}_{directions[i]}");
        return hashes;
    }

    /// <summary>자동 시간 진행과 중복되지 않도록 이번 걸음 동안만 직접 프레임을 지정합니다.</summary>
    internal void Sample(Animator animator, int direction, bool pushing, float phase)
    {
        int hash = (pushing ? Push : Walk)[direction];
        if (!_active)
        {
            if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController ||
                !animator.HasState(0, hash)) return;
            _active = animator;
            _originalSpeed = animator.speed;
            animator.speed = 0f;
        }
        _active.Play(hash, 0, Mathf.Repeat(phase, 1f));
    }

    /// <summary>도착이나 이동 취소 시 평지, 회전, 사망 연출의 원래 재생 속도를 복원합니다.</summary>
    internal void Restore()
    {
        if (_active) _active.speed = _originalSpeed;
        _active = null;
    }
}
