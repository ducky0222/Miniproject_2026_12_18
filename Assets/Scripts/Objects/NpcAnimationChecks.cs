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
            actor.Begin(renderer);
            var effect = host.transform.Find("Effect").GetComponent<Animator>();
            var overlay = effect.GetComponent<SpriteRenderer>();
            if (animator.runtimeAnimatorController.animationClips.Length != 27 || animator.applyRootMotion)
                throw new InvalidOperationException("NPC 컨트롤러의 클립 수와 루트 모션 설정을 확인하세요.");
            const string codes = "URDL";
            var restartClips = new[] { "Restart_U", "Restart_R", "Revive_D", "Restart_L" };
            void CheckClip(string expected)
            {
                animator.Update(0.01f);
                var info = animator.GetCurrentAnimatorClipInfo(0);
                if (info.Length != 1 || info[0].clip.name != expected || !renderer.sprite ||
                    !UnityEditor.AssetDatabase.GetAssetPath(info[0].clip).StartsWith(expected == "NPC_Ghost"
                        ? "Assets/animation/Effect/NPC_Ghost/" : "Assets/animation/NPC1/"))
                    throw new InvalidOperationException($"NPC 클립 선택 실패 · {expected}");
            }

            void CheckEffect(string name, float seconds)
            {
                if (!effect.isActiveAndEnabled || !overlay.sprite || overlay.sortingOrder != renderer.sortingOrder + 1)
                    throw new InvalidOperationException($"이펙트 표시 오류 · {name}");
                var clip = effect.GetCurrentAnimatorClipInfo(0)[0].clip;
                if (clip.name != name || clip.isLooping || !Mathf.Approximately(effect.speed * seconds, clip.length))
                    throw new InvalidOperationException($"이펙트 클립 또는 속도 오류 · {name}");
            }

            void CheckDeathStage(string name, bool final)
            {
                CheckClip(name);
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.loop || actor.AdvanceDeath())
                    throw new InvalidOperationException($"반복 재생 또는 조기 종료 · {name}");
                float duration = animator.GetCurrentAnimatorClipInfo(0)[0].clip.length / info.speedMultiplier;
                animator.Update(duration + 0.02f);
                if (final && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
                    throw new InvalidOperationException($"사망 클립 미완료 · {name}");
                if (actor.AdvanceDeath() != final)
                    throw new InvalidOperationException($"사망 연출 종료 판정 오류 · {name}");
            }

            for (int i = 0; i < 4; i++)
            {
                actor.ResetState((CubeEdge)i);
                CheckClip($"Idle_{codes[i]}");
                if (actor.BeginTurn((CubeEdge)i) != 0f) throw new InvalidOperationException("직진 중 회전 발생");
                CheckClip($"Walk_{codes[i]}");
                var landing = renderer.sprite;
                actor.SampleEdgeStep(0.25f);
                CheckClip($"Walk_{codes[i]}");
                if (renderer.sprite == landing) throw new InvalidOperationException("NPC 보행 중간 프레임 오류");
                actor.SampleEdgeStep(0.5f);
                CheckClip($"Walk_{codes[i]}");
                if (renderer.sprite != landing) throw new InvalidOperationException("NPC 모서리 접지 프레임 오류");
                actor.EndEdgeStep();
                if (!Mathf.Approximately(animator.speed, 1f)) throw new InvalidOperationException("NPC 보행 속도 복원 실패");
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
                actor.ResetState((CubeEdge)i);
                actor.BeginDeath(true);
                CheckDeathStage($"Fade_{codes[i]}", false);
                CheckDeathStage("NPC_Ghost", true);
                actor.ResetState((CubeEdge)i);
                CheckClip($"Idle_{codes[i]}");
                actor.BeginDeath(false);
                if (i == 0) CheckDeathStage("Turn_U_R", false);
                if (i == 0 || i == 1) CheckDeathStage("Turn_R_D", false);
                if (i == 3) CheckDeathStage("Turn_L_D", false);
                CheckDeathStage("Burst", false);
                CheckDeathStage("NPC_Ghost", true);

                actor.PlayRestart((CubeEdge)i);
                CheckClip(restartClips[i]);
                CheckEffect("NPC_Spawn", actor.RestartDuration);
                var restartClip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                if (!actor.IsRestarting || restartClip.isLooping || actor.AdvanceRestart() ||
                    !Mathf.Approximately(animator.GetFloat("RestartSpeed") * actor.RestartDuration, restartClip.length))
                    throw new InvalidOperationException($"등장 클립 또는 속도 오류 · {restartClips[i]}");
                animator.Update(actor.RestartDuration + 0.02f);
                if (!actor.AdvanceRestart() || actor.IsRestarting || effect.gameObject.activeSelf)
                    throw new InvalidOperationException($"등장 연출 종료 전환 오류 · {restartClips[i]}");
                CheckClip($"Idle_{codes[i]}");

                actor.ResetState((CubeEdge)i);
                actor.BeginVictory();
                void CheckVictoryTurn(string expectedTurn)
                {
                    CheckClip(expectedTurn);
                    var info = animator.GetCurrentAnimatorStateInfo(0);
                    if (info.loop || actor.AdvanceVictory())
                        throw new InvalidOperationException($"승리 회전 조기 종료 · {expectedTurn}");
                    float turnDur = animator.GetCurrentAnimatorClipInfo(0)[0].clip.length / info.speedMultiplier;
                    animator.Update(turnDur + 0.02f);
                    actor.AdvanceVictory();
                }
                if (i == 0) CheckVictoryTurn("Turn_U_R");
                if (i == 0 || i == 1) CheckVictoryTurn("Turn_R_D");
                if (i == 3) CheckVictoryTurn("Turn_L_D");
                CheckClip("NPC_Victory");
                CheckEffect("NPC_Win", actor.VictoryDuration);
                effect.Update(actor.VictoryDuration + 0.02f);
                actor.SendMessage("Update");
                if (effect.gameObject.activeSelf) throw new InvalidOperationException("승리 이펙트 종료 실패");
                var victoryClip = animator.GetCurrentAnimatorClipInfo(0)[0].clip;
                if (actor.CurrentAction != Npc.NpcAction.Victory || actor.CurrentDirection != Npc.NpcDirection.Down ||
                    !victoryClip.isLooping ||
                    !Mathf.Approximately(animator.GetFloat("VictorySpeed") * actor.VictoryDuration, victoryClip.length))
                    throw new InvalidOperationException("승리 클립 반복 또는 속도 오류");
            }
            return "NPC 대기·걷기·면 이동 각 4개, 회전 8개, Fade·Burst·Ghost·Restart·Spawn·Victory·Win 4방향 검증 완료";
        }
        finally
        {
            UnityEngine.Object.Destroy(host);
        }
    }
}
#endif
