using System.Collections.Generic;
using UnityEngine;

/// <summary>스테이지에서 선택 가능한 오브젝트 정의를 종류와 세부 종류로 조회합니다.</summary>
[CreateAssetMenu(fileName = "MapObjectCatalog", menuName = "Game/Map Object Catalog")]
public sealed class MapObjectCatalog : ScriptableObject
{
    #region Constants and Fields

    // 분류와 세부 번호로 조회할 정의 목록입니다.
    [Tooltip("같은 분류와 세부 번호 조합은 한 번만 등록하세요.")]
    [SerializeField] private List<MapObjectDefinition> _definitions = new();

    #endregion

    #region Public Properties

    /// <summary>배치 도구와 풀이 참조하는 오브젝트 정의 목록입니다.</summary>
    public IReadOnlyList<MapObjectDefinition> Definitions => _definitions;

    #endregion

    #region Public Methods

    /// <summary>일치하는 배치 정의를 찾습니다. 등록되지 않은 조합은 null을 반환합니다.</summary>
    /// <param name="type">맵 오브젝트 분류입니다.</param>
    /// <param name="subtype">해당 세부 enum의 숫자 값입니다.</param>
    /// <returns>분류와 세부 번호가 일치하는 정의이며 없으면 null입니다.</returns>
    public MapObjectDefinition Find(MapObjectType type, int subtype = 0)
    {
        foreach (var entry in _definitions)
        {
            if (entry && entry.ObjectType == type && entry.Subtype == subtype) return entry;
        }
        return null;
    }

    /// <summary>누락된 참조, 중복 분류 및 같은 Prefab의 상충하는 설정을 검사합니다.</summary>
    /// <param name="error">첫 오류의 내용입니다. 유효하면 null입니다.</param>
    /// <returns>검증을 통과하면 true이고 실패하면 error에 원인을 기록합니다.</returns>
    public bool Validate(out string error)
    {
        for (int i = 0; i < _definitions.Count; i++)
        {
            var entry = _definitions[i];
            if (!entry || !entry.Prefab || entry.ObjectType == MapObjectType.None)
            {
                error = $"정의 목록의 {i}번 항목에 종류 또는 Prefab이 없습니다.";
                return false;
            }
            if (entry.IsPooled && (entry.MaxPoolSize < 1 || entry.PrewarmCount < 0 ||
                entry.PrewarmCount > entry.MaxPoolSize))
            {
                error = $"{entry.name}의 사전 생성 수와 최대 보관 수를 확인하세요.";
                return false;
            }

            for (int j = 0; j < i; j++)
            {
                var other = _definitions[j];
                if (entry.ObjectType == other.ObjectType && entry.Subtype == other.Subtype)
                {
                    error = $"{entry.name}과 {other.name}의 종류가 중복됩니다.";
                    return false;
                }
                if (entry.Prefab == other.Prefab && entry.IsPooled && other.IsPooled &&
                    (entry.MaxPoolSize != other.MaxPoolSize || entry.PrewarmCount != other.PrewarmCount))
                {
                    error = $"{entry.name}과 {other.name}의 공유 Prefab 보관 설정이 다릅니다.";
                    return false;
                }
            }
        }
        error = null;
        return true;
    }

    #endregion
}
