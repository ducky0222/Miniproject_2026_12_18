using UnityEngine;

public class SceneBGM : MonoBehaviour
{
    [SerializeField] private int index; // Bgm ClipsÀÇ Element ¹øÈ£

    private void Start()
    {
        AudioManager.Instance?.PlayBGM(index);
    }
}