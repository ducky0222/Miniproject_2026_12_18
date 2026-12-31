using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>맵 미리보기 모델의 플레이어 시작 면 탐지, 4방향 인접면 전환과 회전 좌표 매핑을 검증합니다.</summary>
public sealed class CubeMapPreviewModelTests
{
    #region Public Methods

    /// <summary>스테이지 설정 시 플레이어가 위치한 면을 기본 방향(0회전)으로 선택하는지 확인합니다.</summary>
    [Test]
    public void SetsPlayerStartingFaceAndResetsOrientation()
    {
        var stage = CreateTestStage(FaceType.Top, 2, 3, CubeEdge.East);
        try
        {
            var model = new CubeMapPreviewModel();
            model.SetStage(stage);

            Assert.AreEqual(FaceType.Top, model.CurrentFace);
            Assert.AreEqual(0, model.Orientation.QuarterTurns);
            Assert.AreEqual("U", model.FaceCode);
            Assert.AreEqual("현재 면 : U (윗면)", model.FaceDisplayLabel);
            Assert.AreEqual(MapObjectType.Player, model.GetCellAtScreen(2, 3).Occupant);
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
    }

    /// <summary>상하좌우 어느 방향이든 4회 연속 전환하면 출발 면과 방향이 정확히 복원되는지 확인합니다.</summary>
    [Test]
    public void StepsAcrossAllFourDirectionsAndReturnsAfterFourTurns()
    {
        var stage = CreateTestStage(FaceType.Front, 1, 1, CubeEdge.North);
        try
        {
            var model = new CubeMapPreviewModel();
            foreach (CubeEdge dir in new[] { CubeEdge.North, CubeEdge.East, CubeEdge.South, CubeEdge.West })
            {
                model.SetStage(stage);
                var startFace = model.CurrentFace;
                var startTurns = model.Orientation.QuarterTurns;

                Assert.IsTrue(model.Step(dir));
                Assert.AreNotEqual(startFace, model.CurrentFace);
                Assert.IsTrue(model.Step(dir));
                Assert.IsTrue(model.Step(dir));
                Assert.IsTrue(model.Step(dir));

                Assert.AreEqual(startFace, model.CurrentFace, $"방향 {dir} 4회 회전 후 원면 불일치");
                Assert.AreEqual(startTurns, model.Orientation.QuarterTurns, $"방향 {dir} 4회 회전 후 회전값 불일치");
            }
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
    }

    /// <summary>회전된 면으로 진입했을 때 화면 좌표와 NPC 출발 방향이 시계 방향 회전을 정확히 반영하는지 확인합니다.</summary>
    [Test]
    public void TransformsCellsAndNpcHeadingAfterRotatedTransition()
    {
        var stage = CreateTestStage(FaceType.Front, 2, 2, CubeEdge.North);
        try
        {
            // Top 면의 (2, 4)(북쪽 중앙)에 Goal을 두고, Front -> East(Right) -> North(Top) 경로로 진입하면 Top이 시계 90도 회전합니다.
            var so = new SerializedObject(stage);
            int topNorthIndex = StageData.GetIndex(FaceType.Top, 2, 4);
            so.FindProperty("_cells").GetArrayElementAtIndex(topNorthIndex)
                .FindPropertyRelative("_occupant").intValue = (int)MapObjectType.Goal;
            so.ApplyModifiedPropertiesWithoutUndo();

            var model = new CubeMapPreviewModel();
            model.SetStage(stage);
            Assert.IsTrue(model.Step(CubeEdge.East));
            Assert.AreEqual(FaceType.Right, model.CurrentFace);
            Assert.IsTrue(model.Step(CubeEdge.North));
            Assert.AreEqual(FaceType.Top, model.CurrentFace);
            Assert.AreEqual(1, model.Orientation.QuarterTurns);

            // 시계 90도 회전된 Top에서 로컬 북쪽(2, 4)은 화면 동쪽(4, 2)에 표시되어야 합니다.
            Assert.AreEqual(MapObjectType.Goal, model.GetCellAtScreen(4, 2).Occupant);
            // 로컬 North 출발 NPC는 시계 90도 회전 후 화면 East로 표시되어야 합니다.
            Assert.AreEqual(CubeEdge.East, model.GetNpcScreenDirection());
        }
        finally
        {
            Object.DestroyImmediate(stage);
        }
    }

    /// <summary>여섯 면 모두 영문 기호와 한글 설명이 규칙대로 반환되는지 확인합니다.</summary>
    [Test]
    public void FormatsFaceLabelsForAllSixFaces()
    {
        Assert.AreEqual("현재 면 : F (앞면)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Front));
        Assert.AreEqual("현재 면 : B (뒷면)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Back));
        Assert.AreEqual("현재 면 : L (좌측)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Left));
        Assert.AreEqual("현재 면 : R (우측)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Right));
        Assert.AreEqual("현재 면 : U (윗면)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Top));
        Assert.AreEqual("현재 면 : D (아랫면)", CubeMapPreviewModel.FormatFaceLabel(FaceType.Bottom));
    }

    #endregion

    #region Private Methods

    /// <summary>지정한 면과 좌표에 플레이어를 배치한 임시 스테이지 데이터를 생성합니다.</summary>
    /// <param name="playerFace">플레이어가 위치할 면입니다.</param>
    /// <param name="x">열 번호(0~4)입니다.</param>
    /// <param name="y">행 번호(0~4)입니다.</param>
    /// <param name="npcHeading">NPC 초기 진행 방향입니다.</param>
    /// <returns>임시 StageData 인스턴스입니다.</returns>
    private static StageData CreateTestStage(FaceType playerFace, int x, int y, CubeEdge npcHeading)
    {
        var stage = ScriptableObject.CreateInstance<StageData>();
        var so = new SerializedObject(stage);
        var cells = so.FindProperty("_cells");
        for (int i = 0; i < cells.arraySize; i++)
            cells.GetArrayElementAtIndex(i).FindPropertyRelative("_occupant").intValue = (int)MapObjectType.None;
        int playerIdx = StageData.GetIndex(playerFace, x, y);
        cells.GetArrayElementAtIndex(playerIdx).FindPropertyRelative("_occupant").intValue = (int)MapObjectType.Player;
        so.FindProperty("_npcStartDirection").intValue = (int)npcHeading;
        so.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }

    #endregion
}
