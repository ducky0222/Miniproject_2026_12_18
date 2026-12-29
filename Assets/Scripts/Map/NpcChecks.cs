#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>같은 배치를 편집 모드에서 논리 검증하고 실행 중에는 연출과 복구까지 검사합니다.</summary>
public sealed partial class PlayableCubemap
{
    /// <summary>검증 결과를 에디터 메뉴에서 확인합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/NPC 및 도착지점 검증")]
    private static void CheckNpcMenu() => Debug.Log(VerifyNpc());

    /// <summary>예제를 순회하고 실행 중에는 이전 테스트 모드의 초기 배치를 복원합니다.</summary>
    /// <returns>모든 검사가 통과하면 검사한 사례를 요약합니다.</returns>
    public static string VerifyNpc()
    {
        var map = Application.isPlaying ? FindTestMap() : null;
        // 기존 검사는 성공 후에도 실행 전 보드를 복원하므로 실제 세션과 분리합니다.
        return map && map._manager ? VerifyTemporaryMaps(npcOnly: true) : VerifyNpc(map);
    }

    /// <summary>지정된 테스트 맵에서만 NPC 예제를 실행합니다.</summary>
    /// <param name="map">편집 모드의 논리 검사에서는 null입니다.</param>
    /// <returns>NPC 경로 및 복원 검사 결과입니다.</returns>
    private static string VerifyNpc(PlayableCubemap map)
    {
        CheckHeadings();
        if (Application.isPlaying && (!map || map._testMode == TestMode.None))
            throw new InvalidOperationException("플레이 전에 PlayableCubemap의 테스트 모드를 켜세요.");
        var mode = map ? map._testMode : TestMode.None;
        int page = map ? map._npcExample : 0;
        int clears = 0;
        void CountClear() => clears++;
        if (map) map.StageCleared += CountClear;
        try
        {
            for (int n = 0; n <= 15; n++)
            {
                int example = Math.Min(n, 14);
                void Check(bool ok, string reason)
                {
                    if (!ok) throw new InvalidOperationException($"NPC 검사 {n + 1} 실패 · {reason}");
                }
                var board = NpcExamples.Create(example);
                if (map) map.ShowNpcExample(example);
                if (n == 15)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        board = board.Plan(CubeEdge.East, out _);
                        Check(board != null, "첫 스테이지 풀이");
                        if (!map) continue;
                        Check(map.TryBeginStep(Vector2.right, 3f, out float duration), "오른쪽 입력");
                        Check(!map.StartNpc(), "걸음 도중 시작 차단");
                        map.AnimateStep(duration, AnimationCurve.Linear(0, 0, 1, 1));
                        map.FinishStep(animate: false);
                    }
                    Check(board.Cells[StageData.GetIndex(FaceType.Right, 1, 3)] == InteractionPiece.Dirt, "흙 생성");
                }

                int start = Array.IndexOf(board.Cells, InteractionPiece.Npc);
                var run = new NpcRun(board, start, CubeEdge.East);
                if (n == 1 || n == 13) Check(run.Exit == CubeEdge.South, "우측 우선");
                if (n == 2) Check(run.Exit == CubeEdge.North, "좌측 회전");
                int steps = 0;
                while (run.State == NpcState.Moving && steps++ < 100)
                {
                    run.Arrive();
                    if (n == 10) Check(run.IsOverloaded == (steps >= 25), "네 번째 반복 경고");
                }
                var expected = n switch
                {
                    3 => NpcState.Stuck,
                    6 or 7 or 8 or 9 or 14 => NpcState.Trapped,
                    10 => NpcState.Repeated,
                    _ => NpcState.Cleared
                };
                Check(run.State == expected, $"기대 {expected}, 실제 {run.State}");
                if (n == 10) Check(steps == 33, "반복 횟수");
                if (n == 11) Check(run.Direction == CubeEdge.South, "큐브 도착 방향");
                if (!map) continue;
                int before = clears;
                int player = map._interaction.Player;
                Check(map.StartNpc() && !map.StartNpc(), "중복 실행 제한");
                Check(!map.TryBeginStep(Vector2.right, 3f, out _), "맵 변경 제한");
                if (n == 1 || n == 2 || n == 13)
                {
                    var origin = map._actor.transform.position;
                    Check(map._npcTurnRemaining > 0f && map._actor.CurrentAction == Npc.NpcAction.Turn, "출발 시 직각 회전");
                    map.TickNpc(map._npcTurnRemaining * 0.5f);
                    Check(map._actor.transform.position == origin, "회전 중 위치 고정");
                    map.TickNpc(map._npcTurnRemaining);
                    Check(map._actor.CurrentAction == Npc.NpcAction.Walk, "회전 후 걷기");
                }
                if (n == 3) Check(map._run.Position == start && map._run.State == NpcState.Stuck &&
                    map._actor.CurrentAction == Npc.NpcAction.Turn, "고립 시 후진 없이 사망 회전");
                var actorScale = map._actor.transform.localScale;
                if (n == 11)
                {
                    Check(map._npcTurnRemaining == 0f, "면 경계 직진");
                    var edgeAnimator = map._actor.GetComponent<Animator>();
                    float speed = edgeAnimator.speed;
                    map.TickNpc((Mathf.Max(0.05f, map._npcSeconds) + map._transition.Duration) * 0.5f);
                    edgeAnimator.Update(0.01f);
                    Check(edgeAnimator.speed == 0f && edgeAnimator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Walk_R"),
                        "면 회전 중 NPC 보행 동기화");
                    var face = map._faces[(int)map.CurrentFace];
                    Check(map._actor.transform.localScale == actorScale * face.localScale.x, "회전 중 NPC 크기");
                    map.RestoreRun();
                    Check(Mathf.Approximately(edgeAnimator.speed, speed), "회전 취소 후 NPC 속도");
                    Check(map._objects[start].transform.localScale == actorScale, "회전 취소 후 NPC 크기");
                    Check(map.StartNpc(), "면 경계 재출발");
                }
                var sprite = map._actor.GetComponent<SpriteRenderer>();
                var original = sprite.color;
                bool flashed = false;
                for (int i = 0; i < 500 && map._run.State == NpcState.Moving; i++)
                {
                    map.TickNpc(Mathf.Max(0.05f, map._npcSeconds / 3f));
                    if (map._run.IsOverloaded && sprite.color != original) flashed = true;
                }
                Check(map._run.State == expected && map._run.Position == run.Position, "실행 결과");
                Check(map._actor.transform.localScale == actorScale, "NPC 도착 크기 복원");
                if (n == 10) Check(flashed, "과부하 점멸");
                Check(map.CurrentFace == CubeBoard.FaceOf(run.Position), "면 추적");
                if (expected == NpcState.Cleared)
                {
                    var animator = map._actor.GetComponent<Animator>();
                    for (int i = 0; i < 2 && map._actor.CurrentAction == Npc.NpcAction.Turn; i++)
                    {
                        animator.Update(0.01f);
                        animator.Update(1f);
                        map._actor.AdvanceVictory();
                    }
                    Check(map._actor.CurrentAction == Npc.NpcAction.Victory &&
                        map._actor.CurrentDirection == Npc.NpcDirection.Down, "성공 시 아래 방향 승리 연출");
                    map.TickNpc(1f);
                }
                else
                {
                    var animator = map._actor.GetComponent<Animator>();
                    var position = map._actor.transform.position;
                    Check(sprite.color == original, "사망 시작 색상");
                    for (int i = 0; i < 2 && map._actor.CurrentAction == Npc.NpcAction.Turn; i++)
                    {
                        animator.Update(0.01f);
                        animator.Update(1f);
                        map.TickNpc(1f);
                    }
                    Check(map._actor.transform.position == position, "사망 중 제자리 회전");
                    Check(map._actor.CurrentAction == (n == 6 ? Npc.NpcAction.Fade : Npc.NpcAction.Burst), "사망 종류");
                    animator.Update(0.01f);
                    map.TickNpc(1f);
                    Check(map._run != null, "사망 연출 중 복구 방지");
                    animator.Update(animator.GetCurrentAnimatorStateInfo(0).length);
                    map.TickNpc(0.01f);
                    Check(map._run != null && map._actor.CurrentAction == Npc.NpcAction.Ghost &&
                        map._actor.transform.position == position, "사망 위치에서 영혼 재생");
                    animator.Update(0.01f);
                    map.TickNpc(0.01f);
                    Check(map._run != null, "영혼 재생 중 복구 방지");
                    animator.Update(animator.GetCurrentAnimatorStateInfo(0).length + 0.02f);
                    map.TickNpc(0.01f);
                }
                Check(clears == before + (expected == NpcState.Cleared ? 1 : 0), "성공 이벤트 횟수");
                if (expected == NpcState.Cleared) map.RestoreRun();
                else if (CubeBoard.FaceOf(start) == map.CurrentFace)
                {
                    Check(map.IsNpcRestarting && !map.StartNpc(), "사망 자동 복구 등장 중 입력 차단");
                    map.CompleteNpcRestart();
                }
                Check(map._run == null && map._interaction.Player == player && map._observer.enabled, "복귀");
                for (int i = 0; i < StageData.CellCount; i++)
                    Check(map._interaction.Cells[i] == board.Cells[i] && map._interaction.Mobile[i] == board.Mobile[i]
                        && map._interaction.Goals[i] == board.Goals[i], "보드 보존");
                Check(map.StartNpc(), "재실행");
                if (n == 10)
                {
                    for (int i = 0; i < 500 && !map._run.IsOverloaded; i++)
                        map.TickNpc(Mathf.Max(0.05f, map._npcSeconds / 3f));
                    Check(map._run.IsOverloaded, "재실행 후 경고 진입");
                }
                map.TickNpc(0.01f);
                map.RestoreRun();
                Check(map._run == null && map._objects[start].transform.localPosition == LocalPosition(start), "수동 복구");
                var restored = map._objects[start].GetComponent<Npc>();
                Check(restored.GetComponent<SpriteRenderer>().color == original, "복귀 시 색상 복원");
                Check(map._npcTurnRemaining == 0f && restored.CurrentAction == Npc.NpcAction.Idle &&
                    restored.CurrentDirection == Npc.NpcDirection.Right, "복귀 시 시선 복원");
                if (n == 11)
                {
                    // 화면 오른쪽으로 면을 넘으면 새 면의 로컬 진행 방향은 남쪽입니다.
                    int destination = run.Position;
                    board.Goals[destination] = false;
                    board.Goals[1] = true;
                    board.Cells[destination] = InteractionPiece.Hole;
                    Check(board.Cells[CubeTopology.GetOppositeIndex(destination)] != InteractionPiece.Hole,
                        "미연결 구멍 배치 확인");
                    map.ShowBoard(board, CubeEdge.East);
                    Check(map.StartNpc(), "면 경계 미연결 구멍 출발");
                    map.TickNpc(map._npcSeconds + map._transition.Duration + 0.01f);
                    Check(map._run.State == NpcState.Trapped && map._actor.CurrentAction == Npc.NpcAction.Fade &&
                        map._actor.CurrentDirection == Npc.NpcDirection.Right, "면 전환 후 화면 방향 유지");
                    map.RestoreRun();
                }
            }
        }
        finally
        {
            if (map)
            {
                map.StageCleared -= CountClear;
                map._npcExample = page;
                map._testMode = mode;
                map.RestartStage();
            }
        }
        return "NPC 예제 15개와 첫 스테이지 풀이 검증 완료";
    }

    /// <summary>임시 데이터로 네 방향의 저장과 복원, 모든 면 경계에서의 방향 변환을 확인합니다.</summary>
    private static void CheckHeadings()
    {
        var source = ScriptableObject.CreateInstance<StageData>();
        var copy = ScriptableObject.CreateInstance<StageData>();
        try
        {
            using var data = new UnityEditor.SerializedObject(source);
            var direction = data.FindProperty("_npcStartDirection");
            for (int d = 0; d < 4; d++)
            {
                direction.intValue = d;
                data.ApplyModifiedPropertiesWithoutUndo();
                UnityEditor.EditorJsonUtility.FromJsonOverwrite(UnityEditor.EditorJsonUtility.ToJson(source), copy);
                if ((int)copy.NpcStartDirection != d) throw new InvalidOperationException("최초 방향 복원 실패");
                for (int f = 0; f < 6; f++)
                {
                    var face = (FaceType)f;
                    int start = StageData.GetIndex(face, d == 1 ? 4 : d == 3 ? 0 : 2, d == 0 ? 4 : d == 2 ? 0 : 2);
                    var crossing = CubeTopology.Cross(face, copy.NpcStartDirection, 2);
                    var board = new InteractionBoard();
                    board.Cells[start] = InteractionPiece.Npc;
                    board.Goals[StageData.GetIndex(crossing.Face, crossing.X, crossing.Y)] = true;
                    var run = new NpcRun(board, start, copy.NpcStartDirection);
                    run.Arrive();
                    if (run.State != NpcState.Cleared || run.Direction != crossing.Direction)
                        throw new InvalidOperationException($"면 경계 이동 실패 {face} {copy.NpcStartDirection}");
                }
            }
        }
        finally
        {
            DestroyImmediate(source);
            DestroyImmediate(copy);
        }
    }
}
#endif
