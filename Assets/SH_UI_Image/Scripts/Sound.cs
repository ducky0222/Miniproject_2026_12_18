using UnityEngine;

public class Sound : MonoBehaviour
{
    [Header("Check ON = Scene Start Play BGM, Script in 'SettingManagers' Object")]
    [SerializeField] private bool playOnStart; // 버튼에 붙일 때는 꺼두기
    [SerializeField] private int startBgmIndex; // Bgm Clips의 Element 번호

    private void Start()
    {
        if (playOnStart) PlayMusic(startBgmIndex);
    }

    public void Play(int index) => AudioManager.Instance?.PlaySFX(index);
    public void PlayMusic(int index) => AudioManager.Instance?.PlayBGM(index);
}