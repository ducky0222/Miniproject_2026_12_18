using System;
using UnityEngine;

/// <summary>스테이지 한 칸의 초기 점유 종류를 저장합니다.</summary>
[Serializable]
public struct CellData
{
    #region Constants and Fields

    [SerializeField] private MapObjectType _occupant;
    [SerializeField] private int _subtype;

    #endregion

    #region Public Properties

    public MapObjectType Occupant => _occupant;
    public int Subtype => _subtype;

    #endregion
}
