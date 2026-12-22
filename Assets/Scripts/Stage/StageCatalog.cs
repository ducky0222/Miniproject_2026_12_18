using System.Collections.Generic;
using UnityEngine;

/// <summary>스테이지 에셋을 플레이 순서대로 보관합니다.</summary>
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
