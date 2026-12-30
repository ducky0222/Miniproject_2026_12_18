using System;
using UnityEngine;

/// <summary>정육면체 여섯 면의 초기 배치와 스테이지 정보를 저장합니다.</summary>
[CreateAssetMenu(fileName = "Stage_001", menuName = "Game/Stage Data")]
public sealed class StageData : ScriptableObject
{
    #region Constants and Fields

    // 각 면의 행과 열에 공통으로 적용하는 칸 수입니다.
    public const int FaceSize = 5;
    // 여섯 면을 한 배열에 저장할 때 필요한 전체 칸 수입니다.
    public const int CellCount = 6 * FaceSize * FaceSize;

    // 이름이나 카탈로그 순서가 바뀌어도 같은 진행 기록을 찾는 키입니다.
    [Tooltip("스테이지마다 고유한 ID를 지정하세요. 배포한 ID는 변경하거나 재사용하지 마세요.")]
    [SerializeField] private string _stageId;
    // 스테이지를 구분하는 표시 이름입니다.
    [Tooltip("스테이지 목록에 사용할 이름을 입력하세요.")]
    [SerializeField] private string _stageName;
    // 기존 스테이지에 별도 값이 없으면 동쪽에서 시작합니다.
    [Tooltip("NPC가 출발할 때 바라볼 면 내부 방향을 선택하세요.")]
    [SerializeField] private CubeEdge _npcStartDirection = CubeEdge.East;
    // 스테이지의 목표나 배치 의도를 기록합니다.
    [Tooltip("스테이지 설명을 입력하세요.")]
    [SerializeField, TextArea] private string _description;
    // 면과 좌표별 초기 배치를 보관합니다.
    [Tooltip("전개도 또는 한 면 확대 화면에서 칸을 편집하세요.")]
    [SerializeField] private CellData[] _cells = new CellData[CellCount];

    #endregion

    #region Public Properties

    /// <summary>진행 기록에 사용하는 고정 ID입니다. 카탈로그 밖의 테스트 맵은 비어 있을 수 있습니다.</summary>
    public string StageId => _stageId;
    /// <summary>스테이지를 표시할 때 사용하는 이름입니다.</summary>
    public string StageName => _stageName;
    /// <summary>화면 회전과 무관한 NPC의 초기 진행 방향입니다.</summary>
    public CubeEdge NpcStartDirection => _npcStartDirection;
    /// <summary>스테이지에 작성된 설명입니다.</summary>
    public string Description => _description;
    /// <summary>배열이 존재하고 여섯 면의 칸 수와 길이가 일치하면 true입니다.</summary>
    public bool HasValidSize => _cells != null && _cells.Length == CellCount;

    #endregion

    #region Public Methods

    /// <summary>스테이지 원본에서 종류와 세부 분류를 함께 읽습니다.</summary>
    /// <param name="index">전체 면 배열의 칸 번호입니다.</param>
    /// <returns>지정한 칸의 초기 점유 정보입니다.</returns>
    public CellData GetCell(int index) => _cells[index];

    /// <summary>지정한 면의 초기 배치를 조회합니다.</summary>
    /// <param name="face">조회할 면입니다.</param>
    /// <param name="x">왼쪽부터 시작하는 열 번호입니다.</param>
    /// <param name="y">아래부터 시작하는 행 번호입니다.</param>
    /// <returns>지정한 좌표에 저장된 점유 종류입니다.</returns>
    public MapObjectType GetOccupant(FaceType face, int x, int y) => _cells[GetIndex(face, x, y)].Occupant;

    /// <summary>면과 로컬 좌표를 저장 배열의 인덱스로 변환합니다.</summary>
    /// <param name="face">정육면체의 면입니다.</param>
    /// <param name="x">0부터 4까지의 열 번호입니다.</param>
    /// <param name="y">0부터 4까지의 행 번호입니다.</param>
    /// <returns>여섯 면을 이어 붙인 배열에서 해당 좌표의 인덱스입니다.</returns>
    public static int GetIndex(FaceType face, int x, int y)
    {
        if ((uint)face >= 6) throw new ArgumentOutOfRangeException(nameof(face));
        if ((uint)x >= FaceSize) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= FaceSize) throw new ArgumentOutOfRangeException(nameof(y));

        return ((int)face * FaceSize + y) * FaceSize + x;
    }

    #endregion
}
