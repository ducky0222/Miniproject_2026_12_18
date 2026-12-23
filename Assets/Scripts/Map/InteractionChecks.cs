#if UNITY_EDITOR
using System;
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
                        map.FinishStep();
                    }
                    Check(map.CurrentFace == CubeBoard.FaceOf(state.Player));
                    Check(UnityEngine.Vector3.Distance(map._player.transform.position,
                        map._faces[(int)map.CurrentFace].TransformPoint(LocalPosition(state.Player))) < 0.001f);
                    for (int i = 0; i < state.Cells.Length; i++)
                    {
                        var obj = map._objects[i];
                        var expected = map.DefinitionFor(state.Cells[i], state.Goals[i]);
                        Check(expected ? obj && obj.Definition == expected && obj.transform.localPosition == LocalPosition(i) : !obj);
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
                        Check(state.Cells[state.HoleB] == (n >= 17 ? first : Empty));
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
            if (map) map.VerifyStageSwitch();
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
        return $"상호작용 {count}개 배치 검증 완료" + (map ? ", 커스텀 맵 전환 검증 완료" : "");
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
            Put(25, MapObjectType.Dig);
            data.ApplyModifiedPropertiesWithoutUndo();

            var curve = UnityEngine.AnimationCurve.Linear(0, 0, 1, 1);
            for (int i = 0; i < 3; i++)
            {
                ShowExample(33);
                if (!TryBeginStep(UnityEngine.Vector2.up, 4, out var duration) || !_plan.ChangesFace)
                    throw new InvalidOperationException("면 회전을 시작하지 못했습니다.");
                AnimateStep(duration * 0.5f, curve);
                if (!LoadStage(sample) || _pending != null || _example != 33 ||
                    _testMode != TestMode.CustomStage || _interaction.HoleA != 0 || _interaction.HoleB != 25)
                    throw new InvalidOperationException("회전 중 커스텀 맵 전환에 실패했습니다.");
                for (int f = 0; f < _faces.Length; f++)
                    if (_faces[f].gameObject.activeSelf != (f == 0) || _faces[f].localRotation != UnityEngine.Quaternion.identity)
                        throw new InvalidOperationException("면 초기화에 실패했습니다.");
                if (TryBeginStep(UnityEngine.Vector2.left, 4, out _) ||
                    !TryBeginStep(UnityEngine.Vector2.right, 4, out duration))
                    throw new InvalidOperationException("NPC 점유 또는 밀기 판정이 올바르지 않습니다.");
                AnimateStep(duration, curve);
                FinishStep();
                if (_interaction.Cells[13] != Puddle || _objects[10].Definition.ObjectType != MapObjectType.Npc ||
                    _objects[14].Definition.ObjectType != MapObjectType.Goal)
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
                var expected = cell.Occupant is MapObjectType.None or MapObjectType.Player
                    ? null : _objectPool.Catalog.Find(cell.Occupant, cell.Subtype);
                if ((_objects[i] ? _objects[i].Definition : null) != expected)
                    throw new InvalidOperationException($"원본 스테이지 {i}번 칸의 표시가 일치하지 않습니다.");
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
