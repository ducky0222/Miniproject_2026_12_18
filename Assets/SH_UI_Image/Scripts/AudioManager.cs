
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

    [System.Serializable]
    private struct BgmEntry
    {
        public string usage;
        public AudioClip clip;
        public float startTime; // 시작 초
        public float endTime;   // 끝 초 (0이면 곡 끝까지)
    }

    private float loopStart;
    private float loopEnd;

    [Header("BGM")]
    [SerializeField] private BgmEntry[] bgmClips; // 곡 등록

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

        BgmEntry e = bgmClips[index];
        PlayRange(e.clip, e.startTime, e.endTime);
    }

    public void PlayBGM(AudioClip clip) => PlayRange(clip, 0f, 0f);

    private void PlayRange(AudioClip clip, float start, float end)
    {
        if (bgmSource == null || clip == null) return;

        start = Mathf.Clamp(start, 0f, Mathf.Max(0f, clip.length - 0.1f));

        // 같은 곡, 같은 구간이 재생 중이면 다시 틀지 않음
        if (bgmSource.clip == clip && bgmSource.isPlaying && loopStart == start && loopEnd == end) return;

        loopStart = start;
        loopEnd = end;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.time = start;
        bgmSource.Play();
    }

    private void Update()
    {
        if (bgmSource == null || !bgmSource.isPlaying) return;

        bool passedEnd = loopEnd > loopStart && bgmSource.time >= loopEnd;
        bool wrapped = bgmSource.time < loopStart - 0.5f; // 곡 끝에서 처음으로 돌아간 경우

        if (passedEnd || wrapped) bgmSource.time = loopStart;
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