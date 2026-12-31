/// <summary>진행 규칙과 저장 매체를 분리합니다. 입출력 실패는 호출자에게 전달합니다.</summary>
public interface ISaveRepository
{
    /// <summary>저장 기록을 읽거나 첫 실행이면 새 기록을 생성합니다.</summary>
    /// <param name="catalog">저장 ID 검증에 사용할 현재 카탈로그입니다.</param>
    /// <returns>게임에서 사용할 독립적인 진행 기록입니다.</returns>
    StageProgressService Load(StageCatalog catalog);

    /// <summary>현재 진행 기록을 영구 저장합니다.</summary>
    /// <param name="progress">저장할 진행 기록입니다.</param>
    void Save(StageProgressService progress);
}
