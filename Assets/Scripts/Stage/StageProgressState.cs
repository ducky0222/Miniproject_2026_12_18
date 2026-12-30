/// <summary>선택 화면에서 표시와 입장 여부를 결정하는 진행 상태입니다.</summary>
public enum StageProgressState
{
    // 목록에 표시하지 않고 입장을 차단합니다.
    Locked = 0,
    // 입장할 수 있지만 아직 성공 기록이 없습니다.
    Unlocked = 1,
    // 성공 표시와 함께 재입장을 허용합니다.
    Cleared = 2
}
