using System.Collections.Generic;
using UnityEngine;

/// <summary>스테이지 에셋을 플레이 순서대로 보관합니다.</summary>
[CreateAssetMenu(fileName = "StageCatalog", menuName = "Game/Stage Catalog")]
public sealed class StageCatalog : ScriptableObject
{
    #region Constants and Fields

    // 스테이지를 목록 순서로 관리합니다.
    [Tooltip("사용할 StageData를 원하는 순서대로 등록하세요.")]
    [SerializeField] private List<StageData> _stages = new();

    #endregion

    #region Public Properties

    /// <summary>카탈로그에 등록된 순서대로 조회하는 스테이지 목록입니다.</summary>
    public IReadOnlyList<StageData> Stages => _stages;

    #endregion
}
