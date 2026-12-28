using System;
using UnityEngine;
using UnityEngine.Audio;

public enum SoundChannel
{
    Master = 0,
    BGM = 1,
    SFX = 2,
}

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    public event Action<SoundChannel, float> OnVolumeChanged;

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private bool keepAcrossScenes = true;

    private readonly float[] volumes = { 1f, 1f, 1f };

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (keepAcrossScenes) DontDestroyOnLoad(gameObject);

        LoadAllVolumes();
    }

    void Start()
    {
        ApplyAllToMixer();
    }

    public float GetVolume(SoundChannel channel)
    {
        return volumes[(int)channel];
    }

    // 인스펙터 On Value Changed (Dynamic float) 직접 연결용
    public void SetMasterVolume(float value) => SetVolume(SoundChannel.Master, value);
    public void SetBGMVolume(float value) => SetVolume(SoundChannel.BGM, value);
    public void SetSFXVolume(float value) => SetVolume(SoundChannel.SFX, value);

    public void SetVolume(SoundChannel channel, float value)
    {
        int idx = (int)channel;
        float clamped = Mathf.Clamp01(value);

        volumes[idx] = clamped;
        ApplyToMixer(channel, clamped);
        PlayerPrefs.SetFloat(GetPrefKey(channel), clamped);

        OnVolumeChanged?.Invoke(channel, clamped);
    }

    public void Save()
    {
        PlayerPrefs.Save();

    }

    private void LoadAllVolumes()
    {
        for (int i = 0; i < volumes.Length; i++)
        {
            SoundChannel ch = (SoundChannel)i;
            volumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(GetPrefKey(ch), 1f));
        }
    }

    private void ApplyAllToMixer()
    {
        for (int i = 0; i < volumes.Length; i++)
        {
            ApplyToMixer((SoundChannel)i, volumes[i]);
        }

    }

    private void ApplyToMixer(SoundChannel channel, float normalizedValue)
    {
        if (audioMixer == null)
        {
            Debug.LogError("SoundManager의 Audio Mixer 칸이 비어 있음");
            return;
        }

        float db = normalizedValue <= 0.0001f ? -80f : Mathf.Log10(normalizedValue) * 20f;
        bool ok = audioMixer.SetFloat(channel.ToString(), db);
        Debug.Log($"{channel}: 값={normalizedValue}, dB={db}, 적용={ok}");
    }

    private static string GetPrefKey(SoundChannel channel) => $"SavedVolume_{channel}";

    void OnDisable()
    {
        Save();
    }

    void OnApplicationQuit()
    {
        Save();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}