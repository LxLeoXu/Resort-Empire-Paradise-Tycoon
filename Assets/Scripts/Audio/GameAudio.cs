using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Moments that make a sound. The GameAudio prefab stores them by number, so add new ones at the end.</summary>
public enum GameSound
{
    Tap, Claim, WaveStart, WaveEnd, SuddenRush, SpeedUp, Build, Upgrade, WorkerMove, Hire, VipArrive, VipEnd, DailyReward
}

/// <summary>
/// The game's sound: one object from Resources/GameAudio with a music and an effects source. It outlives scene loads,
/// so windows and loading a save don't touch the music. BackgroundAudioMute silences it while the game is minimised.
/// </summary>
public sealed class GameAudio : MonoBehaviour
{
    [Serializable]
    private sealed class Effect
    {
        public GameSound sound;
        [Tooltip("Pri viacerých sa vyberie náhodný.")]
        public AudioClip[] clips;
        [NonSerialized] public float playedAt = -1f;
    }

    private const float RepeatGap = 0.05f;
    private const float WaveEndPhrase = 1.6f;

    private static GameAudio instance;

    [Tooltip("Hudba: hrá dookola od štartu hry.")]
    [SerializeField] private AudioSource music;
    [Tooltip("Efekty: krátke zvuky cez Play. Hlasitosť platí pre všetky, nech ostanú tichšie ako hudba.")]
    [SerializeField] private AudioSource effects;
    [SerializeField] private Effect[] sounds;

    private Selectable[] selectables = new Selectable[64];
    private float waveEndOver;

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

    /// <summary>Plays a short sound over the music. Silent while a save loads: a restored wave has already started.</summary>
    public static void Play(GameSound sound)
    {
        if (instance == null || GamePersistence.IsRestoring) return;
        if (sound == GameSound.VipArrive) instance.StartCoroutine(instance.PlayAfterWaveEnd(sound));
        else instance.PlayNow(sound);
    }

    // A VIP arrives in the frame the wave ends, in no fixed order: let the wave's closing phrase finish first.
    private IEnumerator PlayAfterWaveEnd(GameSound sound)
    {
        do yield return null; while (Time.unscaledTime < waveEndOver);
        PlayNow(sound);
    }

    private void PlayNow(GameSound sound)
    {
        foreach (var effect in sounds)
        {
            if (effect.sound != sound || effect.clips.Length == 0) continue;
            // Several workers moved at once would stack the same clip into one loud hit.
            if (effect.playedAt >= 0f && Time.unscaledTime - effect.playedAt < RepeatGap) return;
            effect.playedAt = Time.unscaledTime;
            if (sound == GameSound.WaveEnd) waveEndOver = Time.unscaledTime + WaveEndPhrase;
            effects.PlayOneShot(effect.clips[UnityEngine.Random.Range(0, effect.clips.Length)]);
            return;
        }
    }

    // Every button taps, also those in windows opened later and those made in code. No window prefab has to know.
    private void LateUpdate()
    {
        if (Selectable.allSelectableCount > selectables.Length) selectables = new Selectable[Selectable.allSelectableCount * 2];
        int count = Selectable.AllSelectablesNoAlloc(selectables);
        for (int i = 0; i < count; i++)
            if (selectables[i] is Button button && !button.TryGetComponent<ButtonTapSound>(out _))
                button.gameObject.AddComponent<ButtonTapSound>();
    }
}
