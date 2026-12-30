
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
        public string usage; // æÓµø° æ≤¥¬ ∞Ó¿Œ¡ˆ ∏ﬁ∏
        public AudioClip clip;
    }

    [System.Serializable]
    private struct BgmEntry
    {
        public string usage;
        public AudioClip clip;
        public float startTime; // Ω√¿€ √ 
        public float endTime;   // ≥° √  (0¿Ã∏È ∞Ó ≥°±Ó¡ˆ)
    }

    private float loopStart;
    private float loopEnd;

    [Header("BGM")]
    [SerializeField] private BgmEntry[] bgmClips; // ∞Ó µÓ∑œ

    [Header("Sound Effects")]
    [SerializeField] private SoundEntry[] sfxClips; // »ø∞˙¿Ω µÓ∑œ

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

    // æ¿¿Ã πŸ≤Ó∏È BGM ≤Ù±‚
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance == this && mode == LoadSceneMode.Single) StopBGM();
    }

    public void StopBGM()
    {
        if (bgmSource != null) bgmSource.Stop();
    }

    // 0π¯∫Œ≈Õ Ω√¿€: PlayBGM(0)¿∫ √π π¯¬∞ ∞Ó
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

        // ∞∞¿∫ ∞Ó, ∞∞¿∫ ±∏∞£¿Ã ¿Áª˝ ¡ﬂ¿Ã∏È ¥ŸΩ√ ∆≤¡ˆ æ ¿Ω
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
        bool wrapped = bgmSource.time < loopStart - 0.5f; // ∞Ó ≥°ø°º≠ √≥¿Ω¿∏∑Œ µπæ∆∞£ ∞ÊøÏ

        if (passedEnd || wrapped) bgmSource.time = loopStart;
    }

    // 0π¯∫Œ≈Õ Ω√¿€: PlaySFX(0)¿∫ √π π¯¬∞ »ø∞˙¿Ω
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

    // ‚îÄ‚îÄ‚îÄ‚îÄ‚îÄ Î≥ºÎ•® ‚îÄ‚îÄ‚îÄ‚îÄ‚îÄ
    public float GetVolume(SoundChannel channel) => volumes[(int)channel];

    // Ïù∏Ïä§ÌéôÌÑ∞ On Value Changed (Dynamic float) ÏßÅÏ†ë Ïó∞Í≤∞Ïö©
    public void SetMasterVolume(float value) => SetVolume(SoundChannel.Master, value);
    public void SetBGMVolume(float value) => SetVolume(SoundChannel.BGM, value);
    public void SetSFXVolume(float value) => SetVolume(SoundChannel.SFX, value);

    public void SetVolume(SoundChannel channel, float value)
    {
        float clamped = Mathf.Clamp01(value);

        volumes[(int)channel] = clamped;
        ApplyToMixer(channel, clamped);
        PlayerPrefs.SetFloat(GetPrefKey(channel), clamped);

        OnVolumeChanged?.Invoke(channel, clamped);
    }

    public void Save() => PlayerPrefs.Save();

    private void LoadAllVolumes()
    {
        for (int i = 0; i < volumes.Length; i++)
        float db = normalizedValue <= 0.0001f ? -80f : Mathf.Log10(normalizedValue) * 20f;
    }
}