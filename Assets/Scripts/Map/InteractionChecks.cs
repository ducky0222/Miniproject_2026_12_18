#if UNITY_EDITOR
using System;
using UnityEngine;
using static InteractionPiece;

/// <summary>별도 어셈블리 없이 편집 모드와 실제 큐브맵에서 같은 배치를 검증한다.</summary>
public sealed partial class PlayableCubemap
{
    /// <summary>Editor 메뉴에서 예제 검증을 실행하고 성공 메시지를 Console에 출력합니다.</summary>
    [UnityEditor.MenuItem("Tools/Test JW/상호작용 검증")]
    private static void CheckExamples() => UnityEngine.Debug.Log(VerifyExamples());

    /// <summary>예제를 검증하고 플레이 모드에서는 커스텀 맵 전환도 검사한 뒤 이전 모드의 초기 배치를 복원합니다.</summary>
    /// <returns>검증을 마친 배치 수를 포함한 메시지입니다.</returns>
    /// <exception cref="InvalidOperationException">실행할 맵이 준비되지 않았거나 기대한 결과와 다를 때 발생합니다.</exception>
    public static string VerifyExamples() => VerifyExamples(UnityEngine.Application.isPlaying ? FindTestMap() : null);

    /// <summary>지정된 테스트 맵에만 예제를 적용합니다.</summary>
    /// <param name="map">편집 모드의 논리 검사에서는 null입니다.</param>
    /// <returns>검증한 배치 수와 전환 결과입니다.</returns>
    private static string VerifyExamples(PlayableCubemap map)
    {
        if (UnityEngine.Application.isPlaying && (!map || map._testMode == TestMode.None || map._interaction == null))
            throw new InvalidOperationException("플레이 전에 PlayableCubemap의 테스트 모드를 켜세요.");
        VerifyOppositeHoles();
        int count = InteractionExamples.Cases.Length;
        var previousMode = map ? map._testMode : TestMode.None;
        int previousExample = map ? map._example : 0;
        var previousStage = map ? map._stage : null;
        try
        {
            for (int n = 0; n < count; n++)
            {
                var state = InteractionExamples.Create(n);
                if (map) map.ShowExample(n);
                // 검증 조건이 거짓이면 화면에서 사용하는 1부터 시작하는 배치 번호로 보고합니다.
                void Check(bool ok)
                {
                    if (!ok) throw new InvalidOperationException($"상호작용 검증 실패 {n + 1}번");
                }
                void Step(CubeEdge direction, bool allowed = true)
                {
                    var next = state.Plan(direction, out _);
                    Check((next != null) == allowed);
                    if (allowed) state = next;
                    if (!map) return;
                    var input = direction == CubeEdge.East ? UnityEngine.Vector2.right : UnityEngine.Vector2.up;
                    Check(map.TryBeginStep(input, 4, out var duration) == allowed);
                    if (allowed)
                    {
                        map.AnimateStep(duration, UnityEngine.AnimationCurve.Linear(0, 0, 1, 1));
                        map.FinishStep(animate: false);
                    }
                    Check(map.CurrentFace == CubeBoard.FaceOf(state.Player));
                    Check(UnityEngine.Vector3.Distance(map._player.transform.position,
                        map._faces[(int)map.CurrentFace].TransformPoint(LocalPosition(state.Player))) < 0.001f);
                    for (int i = 0; i < state.Cells.Length; i++)
                    {
                        var obj = map._objects[i];
                        var expected = map.DefinitionFor(state.Cells[i]);
                        Check(expected ? obj && obj.Definition == expected && obj.transform.localPosition == LocalPosition(i) : !obj);
                        var goal = map._goals[i];
                        Check(state.Goals[i] ? goal && goal.Definition.ObjectType == MapObjectType.Goal &&
                            goal.transform.localPosition == LocalPosition(i) : !goal);
                    }
                }
                var (first, target, expected) = InteractionExamples.Cases[n];
                if (n >= 17 && n < 29)
                {
                    Step(CubeEdge.East);
                    Check(state.Mobile[12]);
                }
                Step(CubeEdge.East, n != 31 && n != 32);
                if (n < 29)
                {
                    Check(state.Cells[13] == expected && state.Mobile[13] == (first == Wind));
                    Check(state.Player == (n == 3 ? 11 : 12));
                    if (target == Hole)
                        Check(state.Cells[StageData.GetIndex(FaceType.Back, 1, 2)] == (n >= 17 ? first : Empty));
                    if (n == 2 || n == 18 || n == 23 || n == 28)
                        Check(state.Cells[8] == target && state.Cells[18] == target);
                    if (n == 3 || n == 18 || n == 23 || n == 28)
                        Check(state.Cells[12] == target && state.Cells[14] == target);
                }
                else switch (n)
                {
                    case 29: Check(state.Cells[13] == Water && state.Cells[14] == Puddle); break;
                    case 30: Check(state.Cells[18] == Puddle && state.Cells[8] == Ice); break;
                    case 31: case 32: Check(state.Player == 11 && state.Cells[12] == first); break;
                    case 33:
                        Check(state.Cells[StageData.GetIndex(FaceType.Top, 3, 0)] == Ice);
                        Step(CubeEdge.North);
                        Check(CubeBoard.FaceOf(state.Player) == FaceType.Top);
                        break;
                    case 34: Step(CubeEdge.East); Check(state.Goals[13] && state.Cells[14] == Dirt); break;
                    case 35: Step(CubeEdge.East); Check(state.Player == 13 && state.Cells[13] == Pit); break;
                }
            }
            if (map)
            {
                map.VerifyEdgeWalk();
                map.VerifyEdgePush();
                map.VerifyGoalOverlap();
                map.VerifyStageSwitch();
            }
        }
        finally
        {
            if (map)
            {
                map._example = previousExample;
                map._stage = previousStage;
                if (previousMode == TestMode.CustomStage) map.LoadStage(previousStage);
                else if (previousMode == TestMode.NpcExample) map.ShowNpcExample(map._npcExample);
                else map.ShowExample(previousExample);
            }
        }
        return $"반대편 150칸, 다중 구멍 및 상호작용 {count}개 배치 검증 완료" + (map ? ", 모서리 24방향, 경계 밀기 8종 4방향, 연속 밀기와 회전 및 커스텀 맵 검증 완료" : "");
    }

    /// <summary>모든 면의 좌표 반전과 여러 쌍 중 접촉한 한 쌍만 반응하는지 확인합니다.</summary>
    private static void VerifyOppositeHoles()
    {
        int[] oppositeFaces = { 1, 0, 3, 2, 5, 4 };
        for (int i = 0; i < StageData.CellCount; i++)
        {
            int other = CubeTopology.GetOppositeIndex(i);
            int x = i % 5, y = i / 5 % 5;
            int offset = i < 100 ? y * 5 + 4 - x : (4 - y) * 5 + x;
            if (other == i || other != oppositeFaces[i / 25] * 25 + offset || CubeTopology.GetOppositeIndex(other) != i)
                throw new InvalidOperationException($"반대편 좌표 오류 · {i}");
        }

        foreach (int pairs in new[] { 1, 2, 3, 6 })
        foreach (var piece in new[] { Water, Fire, Dirt, Ice, InteractionPiece.Tree, Rock })
        {
            var board = new InteractionBoard { Player = 11 };
            bool movable = !InteractionBoard.IsItem(piece);
            board.Cells[12] = piece;
            board.Mobile[12] = movable;
            board.Cells[13] = board.Cells[36] = Hole;
            for (int i = 0; i < pairs - 1; i++)
                board.Cells[i] = board.Cells[29 - i] = Hole;
            var result = board.Plan(CubeEdge.East, out _);
            var entry = piece == Water ? Puddle : piece == Fire ? Pit : Empty;
            if (result == null || result.Cells[13] != entry || result.Cells[36] != (movable ? piece : Empty) ||
                result.Mobile[36] != movable || result.Player != 12 || result.Cells[12] != Empty)
                throw new InvalidOperationException($"구멍 반응 오류 · {pairs}쌍 · {piece}");
            for (int i = 0; i < pairs - 1; i++)
                if (result.Cells[i] != Hole || result.Cells[29 - i] != Hole)
                    throw new InvalidOperationException("무관한 구멍 쌍 변경");

            board.Cells[36] = Empty;
            if (board.Plan(CubeEdge.East, out _) != null || board.Cells[12] != piece || board.Mobile[12] != movable)
                throw new InvalidOperationException("미연결 구멍 밀기 차단 오류");
            board.Cells[36] = Fire;
            board.Cells[37] = Hole;
            if (board.Plan(CubeEdge.East, out _) != null || board.Cells[36] != Fire)
                throw new InvalidOperationException("대응하지 않는 구멍 연결 오류");
            board.Cells[36] = Hole;
            if (board.Plan(CubeEdge.East, out _) == null)
                throw new InvalidOperationException("미연결 구멍이 다른 쌍을 차단함");
            board.Player = 12;
            board.Cells[12] = Empty;
            board.Mobile[12] = false;
            var pass = board.Plan(CubeEdge.East, out _);
            if (pass == null || pass.Player != 13 || pass.Cells[13] != Hole || pass.Cells[36] != Hole)
                throw new InvalidOperationException("플레이어 통과 시 구멍 변경");
        }
    }

    /// <summary>경계를 넘는 물체의 외형, 이동 확정 후 배치, 연속 밀기와 면 회전을 검증합니다.</summary>
    private void VerifyEdgePush()
    {
        var curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        using var settings = new UnityEditor.SerializedObject(_transition);
        bool enabled = settings.FindProperty("_enableEdgePush").boolValue;
        float start = settings.FindProperty("_edgePushStart").floatValue;
        float width = enabled ? Mathf.Clamp01(settings.FindProperty("_edgeScaleCurve").animationCurveValue.Evaluate(0.5f)) : 1f;
        float alpha = enabled ? Mathf.Clamp01(settings.FindProperty("_edgeFadeCurve").animationCurveValue.Evaluate(0.5f)) : 1f;
        foreach (var piece in new[] { Fire, Water, Dirt, Grass, Wind, Ice, InteractionPiece.Tree, Rock })
        foreach (var input in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
        {
            int player = StageData.GetIndex(FaceType.Front, 2 + (int)input.x, 2 + (int)input.y);
            var edge = GetScreenDirection(input);
            int source = CubeBoard.Advance(player, edge, out _);
            int target = CubeBoard.Advance(source, edge, out _);
            var board = new InteractionBoard { Player = player };
            board.Cells[source] = piece;
            board.Mobile[source] = !InteractionBoard.IsItem(piece);
            ShowBoard(board, edge);
            var item = _objects[source];
            var scale = item.transform.localScale;
            var color = item.Renderer.color;
            Check(TryBeginStep(input, 3f, out var duration), "경계 밀기 시작");
            float elapsed = duration * (start + 1f) * 0.5f;
            AnimateStep(elapsed, curve);
            AnimateStep(elapsed, curve);
            var expected = scale;
            if (input.x != 0f) expected.x *= width;
            else expected.y *= width;
            Check(item.transform.localScale == expected && Mathf.Approximately(item.Renderer.color.a, color.a * alpha),
                $"이동축 축소와 투명도 · {piece} {input}");
            AnimateStep(duration, curve);
            FinishStep(animate: false);
            Check(CurrentFace == FaceType.Front && _interaction.Cells[target] == piece &&
                _interaction.Mobile[target] == board.Mobile[source] && _objects[target].transform.localScale == scale &&
                _objects[target].Renderer.color == color, $"도착 면 외형 복원 · {piece} {input}");
        }

        var line = new InteractionBoard { Player = 12 };
        line.Cells[13] = Fire;
        line.Cells[14] = Water;
        ShowBoard(line, CubeEdge.East);
        var rear = _objects[13].transform.localScale;
        var front = _objects[14].transform.localScale;
        var tint = _objects[14].Renderer.color;
        Check(TryBeginStep(Vector2.right, 3f, out var time), "연속 밀기 시작");
        AnimateStep(time * 0.8f, curve);
        Check(_objects[13].transform.localScale == rear && _objects[13].Renderer.color.a > 0f, "뒤 원소 유지");
        ShowBoard(line, CubeEdge.East);
        Check(_objects[14].transform.localScale == front && _objects[14].Renderer.color == tint, "밀기 취소");
        line.Cells[85] = Fixed;
        ShowBoard(line, CubeEdge.East);
        Check(!TryBeginStep(Vector2.right, 3f, out _) && _objects[14].Renderer.color == tint, "막힌 경계");

        // 윗면에서 오른쪽으로 이동하면 도착 면에서는 아래를 향합니다.
        int top = StageData.GetIndex(FaceType.Top, 4, 2);
        int first = CubeBoard.Advance(top, CubeEdge.East, out var heading);
        int second = CubeBoard.Advance(first, heading, out _);
        var incoming = new InteractionBoard { Player = top };
        incoming.Cells[first] = Water;
        incoming.Cells[second] = Dirt;
        ShowBoard(incoming, CubeEdge.East);
        Check(TryBeginStep(Vector2.right, 3f, out time), "회전 밀기 시작");
        AnimateStep(time * 0.5f, curve);
        var delta = StepVector(heading) * _transition.WalkProgress;
        Check(_objects[first].transform.localPosition == LocalPosition(first) + delta &&
            _objects[second].transform.localPosition == LocalPosition(second) + delta, "도착 면에서 함께 이동");
        FinishStep(animate: false);
        Check(_interaction.Cells[second] == Water && _interaction.Player == first, "회전 밀기 확정");

        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"경계 밀기 검사 실패 · {reason}");
        }
    }

    /// <summary>양쪽 면의 실제 좌표를 기준으로 회전 전반과 후반의 발 위치를 검사합니다.</summary>
    private void VerifyEdgeWalk()
    {
        var curve = AnimationCurve.Linear(0, 0, 1, 1);
        var walker = _player.transform;
        var original = walker.localScale;
        using var settings = new UnityEditor.SerializedObject(_transition);
        var foot = walker.TransformVector(Vector3.down * settings.FindProperty("_playerFootOffset").floatValue);
        var rotation = settings.FindProperty("_rotationCurve").animationCurveValue;
        foreach (FaceType face in Enum.GetValues(typeof(FaceType)))
        foreach (var input in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
        {
            int start = StageData.GetIndex(face, 2 + (int)input.x * 2, 2 + (int)input.y * 2);
            ShowBoard(new InteractionBoard { Player = start }, CubeEdge.East);
            if (!TryBeginStep(input, 4f, out var duration) || !_plan.ChangesFace ||
                !Mathf.Approximately(duration, 0.25f + _transition.Duration))
                throw new InvalidOperationException($"모서리 출발 또는 시간 오류 · {face} {input}");
            for (int i = 0; i <= 4; i++)
            {
                float progress = i * 0.25f;
                AnimateStep(_halfStep + progress * _rotationTime, curve);
                float t = Mathf.Clamp01(rotation.Evaluate(progress));
                float distance = _transition.ApproachDistance + t * (1f - 2f * _transition.ApproachDistance);
                var index = distance <= 0.5f ? start : _plan.Target;
                var root = _faces[(int)CubeBoard.FaceOf(index)];
                var direction = index == start ? (Vector3)input : EdgeVector(_plan.Arrival);
                var point = root.TransformPoint(LocalPosition(index) + direction * (index == start ? distance : distance - 1f));
                float scale = root.localScale.x;
                if (Vector3.Distance(walker.localScale, original * scale) > 0.0001f ||
                    Vector3.Distance(walker.position + foot * scale, point + foot) > 0.0001f)
                    throw new InvalidOperationException($"회전 중 접지 오류 · {face} {input} {progress}");
            }
            FinishStep(animate: false);
            if (walker.localScale != original || walker.position != TargetPosition())
                throw new InvalidOperationException("플레이어 도착 후 위치 또는 크기 복원 실패");
        }

        Vector3 EdgeVector(CubeEdge edge) => edge switch
        {
            CubeEdge.North => Vector3.up, CubeEdge.East => Vector3.right,
            CubeEdge.South => Vector3.down, _ => Vector3.left
        };
    }

    /// <summary>원소, 이동 가능 장애물, 플레이어 및 NPC와 깃발이 겹칠 때의 상시 렌더링과 반투명 처리를 검증합니다.</summary>
    private void VerifyGoalOverlap()
    {
        var curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"깃발 겹침 검증 실패 · {reason}");
        }
        void Step(Vector2 input)
        {
            Check(TryBeginStep(input, 4f, out var duration), $"이동 시작 {input}");
            AnimateStep(duration, curve);
            FinishStep(animate: false);
        }

        ShowBoard(InteractionExamples.Create(34), CubeEdge.East);
        var goal = _goals[13];
        Check(goal && goal.gameObject.activeSelf && Mathf.Approximately(goal.Renderer.color.a, 1f) &&
            goal.Renderer.sortingOrder == 0, "초기 깃발 불투명 상태");

        Step(Vector2.right);
        Check(_objects[13] && _objects[13].Definition == DefinitionFor(Dirt) && _goals[13] == goal &&
            goal.gameObject.activeSelf && Mathf.Approximately(goal.Renderer.color.a, _goalOverlapAlpha) &&
            goal.Renderer.sortingOrder == Goal.OverlapSortingOrder, "원소 겹침 시 깃발 유지 및 반투명");

        Step(Vector2.right);
        Check(!_objects[13] && _interaction.Player == 13 && _goals[13] == goal && goal.gameObject.activeSelf &&
            Mathf.Approximately(goal.Renderer.color.a, _goalOverlapAlpha) &&
            goal.Renderer.sortingOrder == Goal.OverlapSortingOrder, "플레이어 겹침 시 깃발 반투명");

        Step(Vector2.up);
        Check(_goals[13] == goal && Mathf.Approximately(goal.Renderer.color.a, 1f) &&
            goal.Renderer.sortingOrder == 0, "겹침 해제 시 깃발 불투명 복구");

        var obstacleBoard = new InteractionBoard { Player = 11 };
        obstacleBoard.Cells[12] = Ice;
        obstacleBoard.Mobile[12] = true;
        obstacleBoard.Goals[13] = true;
        ShowBoard(obstacleBoard, CubeEdge.East);
        var obstacleGoal = _goals[13];
        Step(Vector2.right);
        Check(_objects[13] && _objects[13].Definition == DefinitionFor(Ice) && _goals[13] == obstacleGoal &&
            obstacleGoal.gameObject.activeSelf &&
            Mathf.Approximately(obstacleGoal.Renderer.color.a, _goalOverlapAlpha) &&
            obstacleGoal.Renderer.sortingOrder == Goal.OverlapSortingOrder, "이동 가능 장애물 겹침 시 깃발 유지 및 반투명");

        var clearBoard = new InteractionBoard { Player = 20 };
        clearBoard.Cells[11] = InteractionPiece.Npc;
        clearBoard.Cells[12] = Dirt;
        clearBoard.Goals[12] = true;
        ShowBoard(clearBoard, CubeEdge.East);
        var clearGoal = _goals[12];
        var baseColor = clearGoal.Renderer.color;
        Check(StartNpc(), "원소 위 깃발 NPC 출발");
        TickNpc(_npcSeconds + 0.05f);
        var clearColor = clearGoal.Renderer.color;
        Check(_run.State == NpcState.Cleared && _goals[12] == clearGoal && clearGoal.gameObject.activeSelf &&
            Mathf.Approximately(clearColor.r, 1f) && Mathf.Approximately(clearColor.g, 0.84f) &&
            Mathf.Approximately(clearColor.b, 0.25f) && Mathf.Approximately(clearColor.a, _goalOverlapAlpha) &&
            clearGoal.Renderer.sortingOrder == Goal.OverlapSortingOrder, "클리어 시 강조색과 반투명 유지");
        RestoreRun();
        Check(_goals[12] == clearGoal && Mathf.Approximately(clearGoal.Renderer.color.r, baseColor.r) &&
            Mathf.Approximately(clearGoal.Renderer.color.a, _goalOverlapAlpha), "복구 시 강조색 해제 및 원소 겹침 유지");
    }

    /// <summary>실제 에셋과 메모리에서 만든 배치를 번갈아 열어 이동 취소와 상호작용을 확인합니다.</summary>
    private void VerifyStageSwitch()
    {
        var original = _stage;
        var sample = UnityEngine.ScriptableObject.CreateInstance<StageData>();
        try
        {
            using var data = new UnityEditor.SerializedObject(sample);
            var cells = data.FindProperty("_cells");
            // 초기 세부 번호 0은 각각 불, 얼음, 구멍을 나타냅니다.
            void Put(int index, MapObjectType type) =>
                cells.GetArrayElementAtIndex(index).FindPropertyRelative("_occupant").intValue = (int)type;
            Put(11, MapObjectType.Player);
            Put(12, MapObjectType.Item);
            Put(13, MapObjectType.InteractableWall);
            Put(10, MapObjectType.Npc);
            Put(14, MapObjectType.Goal);
            Put(0, MapObjectType.Dig);
            Put(29, MapObjectType.Dig);
            data.ApplyModifiedPropertiesWithoutUndo();

            var curve = UnityEngine.AnimationCurve.Linear(0, 0, 1, 1);
            for (int i = 0; i < 3; i++)
            {
                ShowExample(33);
                var originalScale = _player.transform.localScale;
                if (!TryBeginStep(UnityEngine.Vector2.up, 4, out var duration) || !_plan.ChangesFace)
                    throw new InvalidOperationException("면 회전을 시작하지 못했습니다.");
                AnimateStep(duration * 0.5f, curve);
                if (!LoadStage(sample) || _player.transform.localScale != originalScale || _pending != null || _example != 33 ||
                    _testMode != TestMode.CustomStage || _interaction.Cells[0] != Hole || _interaction.Cells[29] != Hole)
                    throw new InvalidOperationException("회전 중 커스텀 맵 전환에 실패했습니다.");
                for (int f = 0; f < _faces.Length; f++)
                    if (_faces[f].gameObject.activeSelf != (f == 0) || _faces[f].localRotation != UnityEngine.Quaternion.identity)
                        throw new InvalidOperationException("면 초기화에 실패했습니다.");
                if (TryBeginStep(UnityEngine.Vector2.left, 4, out _) ||
                    !TryBeginStep(UnityEngine.Vector2.right, 4, out duration))
                    throw new InvalidOperationException("NPC 점유 또는 밀기 판정이 올바르지 않습니다.");
                AnimateStep(duration, curve);
                FinishStep(animate: false);
                if (_interaction.Cells[13] != Puddle || _objects[10].Definition.ObjectType != MapObjectType.Npc ||
                    _objects[14] || !_goals[14] || _goals[14].Definition.ObjectType != MapObjectType.Goal)
                    throw new InvalidOperationException("상호작용 결과 또는 NPC와 목표 표시가 올바르지 않습니다.");
                RestartStage();
                if (_interaction.Cells[13] != Ice || !TryBeginStep(UnityEngine.Vector2.right, 4, out duration))
                    throw new InvalidOperationException("커스텀 배치를 복원하지 못했습니다.");
                AnimateStep(duration * 0.5f, curve);
                ShowExample(_example);
                if (_pending != null || _testMode != TestMode.InteractionExample || _interaction.Player != 21)
                    throw new InvalidOperationException("이동 중 예제 복귀에 실패했습니다.");
            }
            if (!LoadStage(original)) throw new InvalidOperationException("원본 스테이지 로드에 실패했습니다.");
            for (int i = 0; i < StageData.CellCount; i++)
            {
                var cell = original.GetCell(i);
                if (cell.Occupant == MapObjectType.Player && _interaction.Player != i)
                    throw new InvalidOperationException("시작 칸이 일치하지 않습니다.");
                var expected = cell.Occupant is MapObjectType.None or MapObjectType.Player or MapObjectType.Goal
                    ? null : _objectPool.Catalog.Find(cell.Occupant, cell.Subtype);
                if ((_objects[i] ? _objects[i].Definition : null) != expected)
                    throw new InvalidOperationException($"원본 스테이지 {i}번 칸의 표시가 일치하지 않습니다.");
                bool hasGoal = cell.Occupant == MapObjectType.Goal;
                if (hasGoal != (_goals[i] != null))
                    throw new InvalidOperationException($"원본 스테이지 {i}번 칸의 목표 표시가 일치하지 않습니다.");
            }
        }
        finally
        {
            _stage = original;
            UnityEngine.Object.Destroy(sample);
        }
    }
}
#endif
