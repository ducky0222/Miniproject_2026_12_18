using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "StageCatalog", menuName = "Game/Stage Catalog")]
public sealed class StageCatalog : ScriptableObject
{
    #region Constants and Fields

    [SerializeField] private List<StageData> _stages = new();

    #endregion

    #region Public Properties

    public IReadOnlyList<StageData> Stages => _stages;

    #endregion
}
