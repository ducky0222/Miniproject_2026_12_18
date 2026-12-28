using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Sound Effects")]
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioClip closeSound;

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

    public void PlayClickSound() => PlaySFX(clickSound);
    public void PlayCloseSound() => PlaySFX(closeSound);

    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        Debug.Log($"재생: {clip.name}, 길이 {clip.length}초, frame {Time.frameCount}");
        if (sfxSource == null || clip == null) return;

        sfxSource.PlayOneShot(clip, volumeScale);
    }
}