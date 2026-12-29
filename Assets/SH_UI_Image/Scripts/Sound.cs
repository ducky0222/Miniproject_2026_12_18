
using UnityEngine;

public class Sound : MonoBehaviour
{
    public void Play(int index) => AudioManager.Instance?.PlaySFX(index);
    public void PlayMusic(int index) => AudioManager.Instance?.PlayBGM(index);
}
