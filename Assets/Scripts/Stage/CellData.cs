using System;
using UnityEngine;

[Serializable]
public struct CellData
{
    #region Constants and Fields

    [SerializeField] private MapObjectType _occupant;

    #endregion

    #region Public Properties

    public MapObjectType Occupant => _occupant;

    #endregion
}
