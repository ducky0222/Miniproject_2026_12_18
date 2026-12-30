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

    #region Public Methods

    /// <summary>진행을 시작하기 전에 목록과 초기 배치 크기, ID의 유효성을 확인합니다.</summary>
    /// <param name="error">잘못된 항목의 위치와 원인입니다. 성공하면 null입니다.</param>
    /// <returns>모든 항목이 유효하고 ID가 고유하면 true입니다.</returns>
    public bool Validate(out string error)
    {
        error = null;
        if (_stages == null || _stages.Count == 0)
            error = "카탈로그에 등록된 스테이지가 없습니다.";
        else
        {
            var ids = new HashSet<string>();
            for (int i = 0; i < _stages.Count; i++)
            {
                var stage = _stages[i];
                if (!stage) error = $"{i + 1}번째 스테이지 참조가 없습니다.";
                else if (!stage.HasValidSize) error = $"{stage.name}의 초기 배치 크기가 잘못되었습니다.";
                else if (string.IsNullOrWhiteSpace(stage.StageId) || stage.StageId.Trim() != stage.StageId)
                    error = $"{stage.name}의 ID가 비어 있거나 양끝에 공백이 있습니다.";
                else if (!ids.Add(stage.StageId)) error = $"중복된 스테이지 ID입니다. {stage.StageId}";
                if (error != null) break;
            }
        }
        return error == null;
    }

    /// <summary>표시 이름과 무관하게 고정 ID로 원본을 찾습니다.</summary>
    /// <param name="stageId">대소문자를 구분하는 고정 ID입니다.</param>
    /// <returns>일치하는 원본이며 등록되지 않은 경우 null입니다.</returns>
    public StageData Find(string stageId)
    {
        int index = IndexOf(stageId);
        return index < 0 ? null : _stages[index];
    }

    /// <summary>카탈로그에 등록된 플레이 순서로 다음 스테이지를 조회합니다.</summary>
    /// <param name="stageId">현재 스테이지의 고정 ID입니다.</param>
    /// <returns>바로 다음 원본이며 미등록 ID이거나 마지막이면 null입니다.</returns>
    public StageData GetNext(string stageId)
    {
        int index = IndexOf(stageId);
        return index < 0 || index + 1 >= _stages.Count ? null : _stages[index + 1];
    }

    #endregion

    #region Private Methods

    /// <summary>고정 ID를 현재 목록 위치로 변환합니다.</summary>
    /// <param name="stageId">조회할 고정 ID입니다.</param>
    /// <returns>목록의 0부터 시작하는 위치이며 찾을 수 없으면 -1입니다.</returns>
    private int IndexOf(string stageId)
    {
        if (_stages == null || string.IsNullOrWhiteSpace(stageId)) return -1;
        for (int i = 0; i < _stages.Count; i++)
            if (_stages[i] && _stages[i].StageId == stageId) return i;
        return -1;
    }

    #endregion
}
