using System;
using System.Collections.Generic;

/// <summary>로컬 JSON에 기록할 진행 정보입니다. 필드 이름은 저장 형식의 일부입니다.</summary>
[Serializable]
internal sealed class StageProgressData
{
    #region Constants and Fields

    // 저장 형식이 변경되면 기존 버전 변환 규칙과 함께 갱신합니다.
    internal const int CurrentVersion = 1;
    // 값이 없으면 0이므로 버전이 누락된 파일을 구분할 수 있습니다.
    public int version;
    // 클리어한 스테이지도 재입장이 가능하도록 포함합니다.
    public List<string> unlockedStageIds;
    // 최초 성공한 스테이지만 중복 없이 보관합니다.
    public List<string> clearedStageIds;

    #endregion
}
