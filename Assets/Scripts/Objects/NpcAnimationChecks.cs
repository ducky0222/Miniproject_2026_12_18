#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>실제 NPC 프리팹의 별도 인스턴스에서 애니메이션 조합을 검사합니다.</summary>
public static class NpcAnimationChecks
{
    /// <summary>플레이 중에 방향별 검증 결과를 출력합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/NPC 애니메이션 검증")]
    private static void CheckMenu() => Debug.Log(Verify());

    /// <summary>실제 Animator 파라미터로 선택된 클립과 회전 배율을 확인합니다.</summary>
    /// <returns>검증한 동작별 개수입니다.</returns>
    public static string Verify()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("플레이 모드에서 실행하세요.");
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Test_JW/Npc.prefab");
        var host = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var actor = host.GetComponent<Npc>();
            var animator = host.GetComponent<Animator>();
            var renderer = host.GetComponent<SpriteRenderer>();
            if (animator.runtimeAnimatorController.animationClips.Length != 16 || animator.applyRootMotion)
                throw new InvalidOperationException("NPC 컨트롤러의 클립 수와 루트 모션 설정을 확인하세요.");
            const string codes = "URDL";
            void CheckClip(string expected)
            {
                animator.Update(0.01f);
                var info = animator.GetCurrentAnimatorClipInfo(0);
                if (info.Length != 1 || info[0].clip.name != expected || !renderer.sprite ||
                    !UnityEditor.AssetDatabase.GetAssetPath(info[0].clip).StartsWith("Assets/animation/NPC1/"))
                    throw new InvalidOperationException($"NPC 클립 선택 실패 · {expected}");
            }

            for (int i = 0; i < 4; i++)
            {
                actor.ResetState((CubeEdge)i);
                CheckClip($"Idle_{codes[i]}");
                if (actor.BeginTurn((CubeEdge)i) != 0f) throw new InvalidOperationException("직진 중 회전 발생");
                CheckClip($"Walk_{codes[i]}");
                for (int side = 1; side <= 3; side += 2)
                {
                    int target = (i + side) & 3;
                    actor.ResetState((CubeEdge)i);
                    CheckClip($"Idle_{codes[i]}");
                    float duration = actor.BeginTurn((CubeEdge)target);
                    CheckClip($"Turn_{codes[i]}_{codes[target]}");
                    var clip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                    if (duration <= 0 || clip.isLooping ||
                        !Mathf.Approximately(animator.GetFloat("TurnSpeed") * duration, clip.length))
                        throw new InvalidOperationException($"재생 시간 또는 반복 설정 오류 · {clip.name}");
                    actor.Walk();
                    CheckClip($"Walk_{codes[target]}");
                    actor.Idle();
                    CheckClip($"Idle_{codes[target]}");
                }
            }
            return "NPC 대기 4개, 걷기 4개, 회전 8개 검증 완료";
        }
        finally
        {
            UnityEngine.Object.Destroy(host);
        }
    }
}
#endif
