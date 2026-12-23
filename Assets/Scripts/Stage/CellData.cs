using System;
using UnityEngine;

/// <summary>스테이지 한 칸의 초기 점유 종류를 저장합니다.</summary>
[Serializable]
public struct CellData
{
    #region Constants and Fields

    // 초기 배치에서 세부 번호를 해석할 기준입니다.
    [Tooltip("칸에 배치할 오브젝트의 분류입니다.")]
    [SerializeField] private MapObjectType _occupant;
    // 분류별 enum의 직렬화 값을 보존합니다.
    [Tooltip("선택한 분류에 해당하는 세부 번호입니다. 세부 구분이 없으면 0입니다.")]
    [SerializeField] private int _subtype;

    #endregion

    #region Public Properties

    /// <summary>스테이지 시작 시 이 칸을 차지하는 종류입니다.</summary>
    public MapObjectType Occupant => _occupant;
    /// <summary>카탈로그에서 점유 종류와 함께 조회할 세부 번호입니다.</summary>
    public int Subtype => _subtype;

    #endregion
}
