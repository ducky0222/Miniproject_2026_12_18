using System;
using UnityEngine;

/// <summary>정육면체 여섯 면의 초기 배치와 스테이지 정보를 저장합니다.</summary>
[CreateAssetMenu(fileName = "Stage_001", menuName = "Game/Stage Data")]
public sealed class StageData : ScriptableObject
{
    #region Constants and Fields

    public const int FaceSize = 5;
    public const int CellCount = 6 * FaceSize * FaceSize;

    [SerializeField] private string _stageName;
    [SerializeField, TextArea] private string _description;
    [SerializeField] private CellData[] _cells = new CellData[CellCount];

    #endregion

    #region Public Properties

    public string StageName => _stageName;
    public string Description => _description;
    public bool HasValidSize => _cells != null && _cells.Length == CellCount;

    #endregion

    #region Public Methods

    /// <summary>스테이지 원본에서 종류와 세부 분류를 함께 읽습니다.</summary>
    /// <param name="index">전체 면 배열의 칸 번호입니다.</param>
    public CellData GetCell(int index) => _cells[index];

    /// <summary>지정한 면의 초기 배치를 조회합니다.</summary>
    /// <param name="face">조회할 면입니다.</param>
    /// <param name="x">왼쪽부터 시작하는 열 번호입니다.</param>
    /// <param name="y">아래부터 시작하는 행 번호입니다.</param>
    public MapObjectType GetOccupant(FaceType face, int x, int y) => _cells[GetIndex(face, x, y)].Occupant;

    /// <summary>면과 로컬 좌표를 저장 배열의 인덱스로 변환합니다.</summary>
    /// <param name="face">정육면체의 면입니다.</param>
    /// <param name="x">0부터 4까지의 열 번호입니다.</param>
    /// <param name="y">0부터 4까지의 행 번호입니다.</param>
    public static int GetIndex(FaceType face, int x, int y)
    {
        if ((uint)face >= 6) throw new ArgumentOutOfRangeException(nameof(face));
        if ((uint)x >= FaceSize) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= FaceSize) throw new ArgumentOutOfRangeException(nameof(y));

        return ((int)face * FaceSize + y) * FaceSize + x;
    }

    #endregion
}
