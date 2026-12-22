/// <summary>풀에서 대여하는 컴포넌트가 직접 초기화하고 정리할 상태를 정의합니다.</summary>
public interface IPoolable
{
    /// <summary>부모와 위치 설정 후 활성화 전에 호출됩니다. 첫 호출은 Awake보다 빠를 수 있습니다.</summary>
    void OnRent();

    /// <summary>명시적 반환 또는 풀 종료 시 비활성화 전에 이벤트와 임시 상태를 정리합니다.</summary>
    void OnReturn();
}
