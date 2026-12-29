using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [System.Serializable]
    private struct SoundEntry
    {
        public string usage; // 어디에 쓰는 곡인지 메모
        public AudioClip clip;
    }

    [Header("BGM")]
    [SerializeField] private SoundEntry[] bgmClips; // 곡 등록

    [Header("Sound Effects")]
    [SerializeField] private SoundEntry[] sfxClips; // 효과음 등록

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // 씬이 바뀌면 BGM 끄기
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance == this && mode == LoadSceneMode.Single) StopBGM();
    }

    public void StopBGM()
    {
        if (bgmSource != null) bgmSource.Stop();
    }

    // 0번부터 시작: PlayBGM(0)은 첫 번째 곡
    public void PlayBGM(int index)
    {
        if (bgmClips == null || index < 0 || index >= bgmClips.Length) return;

        PlayBGM(bgmClips[index].clip);
    }

    public void PlayBGM(AudioClip clip)
    {
        if (bgmSource == null || clip == null) return;

        // 같은 곡이 재생 중이면 처음부터 다시 틀지 않음
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;

        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }

    // 0번부터 시작: PlaySFX(0)은 첫 번째 효과음
    public void PlaySFX(int index)
    {
        if (sfxClips == null || index < 0 || index >= sfxClips.Length) return;

        PlaySFX(sfxClips[index].clip);
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if (sfxSource == null || clip == null) return;

        sfxSource.PlayOneShot(clip, volumeScale);
    }
}