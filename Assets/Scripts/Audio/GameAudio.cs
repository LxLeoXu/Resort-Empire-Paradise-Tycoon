using UnityEngine;

/// <summary>
/// The game's sound: one object from Resources/GameAudio with a music and an effects source. It outlives scene loads,
/// so windows and loading a save don't touch the music. BackgroundAudioMute silences it while the game is minimised.
/// </summary>
public sealed class GameAudio : MonoBehaviour
{
    private static GameAudio instance;

    [Tooltip("Hudba: hrá dookola od štartu hry.")]
    [SerializeField] private AudioSource music;
    [Tooltip("Efekty: krátke zvuky cez PlayEffect.")]
    [SerializeField] private AudioSource effects;

    // After the scene has loaded: the music starts with the picture and the camera's AudioListener is there to hear it.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var prefab = Resources.Load<GameAudio>("GameAudio");
        if (prefab == null) { Debug.LogError("GameAudio prefab is missing from Resources."); return; }
        instance = Instantiate(prefab);
        instance.name = "GameAudio";
        DontDestroyOnLoad(instance.gameObject);
        instance.music.Play();
    }

    private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += RestartMusic;
    private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= RestartMusic;

    // A new output device (headphones, Bluetooth) can reset the audio system, which stops every source for good.
    private void RestartMusic(bool deviceWasChanged)
    {
        if (!music.isPlaying) music.Play();
    }

    /// <summary>Plays a short sound over the music.</summary>
    public static void PlayEffect(AudioClip clip)
    {
        if (instance != null && clip != null) instance.effects.PlayOneShot(clip);
    }
}
