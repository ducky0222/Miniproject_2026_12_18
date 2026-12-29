#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>현재 플레이어의 컨트롤러를 별도의 실행 인스턴스에 연결해 방향별 전환을 검사합니다.</summary>
public static class PlayerTurnChecks
{
    /// <summary>플레이 중에만 임시 플레이어를 만들어 회전과 후속 동작을 확인합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/플레이어 회전 검증")]
    private static void CheckMenu() => Debug.Log(Verify());

    /// <summary>직접 상태를 지정하지 않고 실제 파라미터로 선택된 클립과 재생 시간을 검사합니다.</summary>
    /// <returns>방향 조합과 후속 동작 검증 결과입니다.</returns>
    public static string Verify()
    {
        var source = UnityEngine.Object.FindFirstObjectByType<Player>();
        if (!Application.isPlaying || !source) throw new InvalidOperationException("플레이어가 있는 씬을 실행하세요.");
        var host = new GameObject("회전 검증");
        host.SetActive(false);
        try
        {
            var renderer = host.AddComponent<SpriteRenderer>();
            var animator = host.AddComponent<Animator>();
            animator.runtimeAnimatorController = source.GetComponent<Animator>().runtimeAnimatorController;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var player = host.AddComponent<Player>();
            host.SetActive(true);
            var edges = new[] { CubeEdge.South, CubeEdge.West, CubeEdge.East, CubeEdge.North };
            const string codes = "DLRU";

            void CheckClip(string expected)
            {
                animator.Update(0.005f);
                var info = animator.GetCurrentAnimatorClipInfo(0);
                if (info.Length != 1 || info[0].clip.name != expected || !renderer.sprite)
                    throw new InvalidOperationException($"플레이어 클립 전환 실패 · {expected}");
            }

            for (int from = 0; from < 4; from++)
            for (int to = 0; to < 4; to++)
            {
                player.ShowStep(edges[from], false, false);
                CheckClip($"Idle_{codes[from]}");
                float duration = player.BeginTurn(edges[to]);
                if (from == to)
                {
                    if (duration != 0f) throw new InvalidOperationException("같은 방향에서 회전이 발생했습니다.");
                    continue;
                }
                string name = $"Turn_{codes[from]}_{codes[to]}";
                CheckClip(name);
                var clip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                if (clip.isLooping || !UnityEditor.AssetDatabase.GetAssetPath(clip).StartsWith("Assets/animation/Player1/Turn/") ||
                    !Mathf.Approximately(duration, from + to == 3 ? 0.22f : 0.15f) ||
                    !Mathf.Approximately(animator.GetFloat("TurnSpeed") * duration, clip.length))
                    throw new InvalidOperationException($"회전 시간 또는 클립 오류 · {name}");
                player.ShowStep(edges[to], true, false);
                CheckClip($"Walk_{codes[to]}");
                player.ShowStep(edges[to], true, true);
                CheckClip($"Push_{codes[to]}");
                player.Idle();
                CheckClip($"Idle_{codes[to]}");
            }
            for (int i = 0; i < edges.Length; i++)
            foreach (bool push in new[] { false, true })
            {
                animator.speed = 0.85f;
                player.ShowStep(edges[i], true, push);
                string state = (push ? "Push_" : "Walk_") + codes[i];
                player.SampleEdgeStep(0.25f);
                CheckClip(state);
                var before = renderer.sprite;
                player.SampleEdgeStep(0.5f);
                CheckClip(state);
                float frame = animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 11f;
                if (before == renderer.sprite || Mathf.FloorToInt(frame) != (i == 3 ? 4 : 3))
                    throw new InvalidOperationException($"모서리 접지 프레임 오류 · {state} · {frame}");
                if (push) player.ResetState();
                else player.EndEdgeStep();
                if (!Mathf.Approximately(animator.speed, 0.85f))
                    throw new InvalidOperationException($"플레이어 속도 복원 실패 · {state}");
            }
            var kbNames = new[] { "Player_Knockback_Down", "Player_Knockback_Left",
                "Player_Knockback_Right", "Player_Knockback_Up" };
            for (int i = 0; i < edges.Length; i++)
            {
                float kbDuration = player.BeginKnockback(edges[i]);
                CheckClip(kbNames[i]);
                var kbClip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                if (kbClip.isLooping || kbDuration <= 0f ||
                    !Mathf.Approximately(animator.GetFloat("KnockbackSpeed") * kbDuration, kbClip.length))
                    throw new InvalidOperationException($"넉백 클립 또는 속도 오류 · {kbNames[i]}");
                player.Idle();
                CheckClip($"Idle_{codes[i]}");
            }
            return "회전 12개, 동일 방향 4개, 걷기·밀기·대기, 면 이동 8종 및 넉백 4방향 검증 완료";
        }
        finally
        {
            UnityEngine.Object.Destroy(host);
        }
    }
}
#endif
