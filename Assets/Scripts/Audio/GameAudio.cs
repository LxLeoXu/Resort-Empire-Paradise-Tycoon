using System;
using System.Collections;
using UnityEngine;

/// <summary>Moments that make a sound. The GameAudio prefab stores them by number, so add new ones at the end.</summary>
public enum GameSound
{
    Claim = 1, WaveStart, WaveEnd, SuddenRush, SpeedUp, Build, Upgrade, WorkerMove, Hire, VipArrive, VipEnd, DailyReward,
    DolphinBreach, DolphinDive, DolphinCall
}

/// <summary>What the player can turn up and down on its own in the settings.</summary>
public enum AudioChannel { Music, Effects, Nature }

/// <summary>
/// The game's sound: one object from Resources/GameAudio with the music, a quiet sea, effects and dolphins. It outlives scene loads,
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
    private const float RestTime = 8f;
    private const float RepeatVolume = 0.5f;
    private const float WaveEndPhrase = 1.6f;
    private const float IslandFade = 3f;
    private const float CallRestMin = 45f, CallRestMax = 90f;
    private const float DolphinPan = 0.5f;
    // The prefab's volumes are heard at this slider position, so there is room to turn them up too (6 dB at the top).
    private const float DefaultLevel = 0.7f;

    private static GameAudio instance;

    [Tooltip("Hudba: hrá dookola od konca úvodnej animácie.")]
    [SerializeField] private AudioSource music;
    [Tooltip("Efekty: krátke zvuky cez Play. Hlasitosť platí pre všetky, nech ostanú tichšie ako hudba.")]
    [SerializeField] private AudioSource effects;
    [Tooltip("Úvodná animácia: jeden zvuk zložený presne na jej časovanie.")]
    [SerializeField] private AudioSource intro;
    [Tooltip("More: tichá slučka pod hudbou, hrá dookola.")]
    [SerializeField] private AudioSource sea;
    [Tooltip("Delfíny: čľupnutie a volanie, znejú z tej strany obrazu, kde delfín skáče.")]
    [SerializeField] private AudioSource dolphins;
    [SerializeField] private Effect[] sounds;

    private float waveEndOver;
    private float nextCall;
    private float musicFull, effectsFull, introFull, seaFull, dolphinsFull;
    private float islandFade;
    private bool islandPlays;

    // After the scene has loaded: the camera's AudioListener is there to hear it.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var prefab = Resources.Load<GameAudio>("GameAudio");
        if (prefab == null) { Debug.LogError("GameAudio prefab is missing from Resources."); return; }
        instance = Instantiate(prefab);
        instance.name = "GameAudio";
        DontDestroyOnLoad(instance.gameObject);
        instance.StartCoroutine(instance.IslandComesIn());
    }

    private void Awake()
    {
        musicFull = music.volume;
        effectsFull = effects.volume;
        introFull = intro.volume;
        seaFull = sea.volume;
        dolphinsFull = dolphins.volume;
        ApplyLevels();
    }

    // The start animation has a sound of its own: the music and the sea rise when the island shows.
    private IEnumerator IslandComesIn()
    {
        do yield return null; while (GameIntro.Playing);
        islandPlays = true;
        music.Play();
        sea.Play();
        for (float t = 0f; t < IslandFade; t += Time.unscaledDeltaTime)
        {
            islandFade = t / IslandFade;
            ApplyLevels();
            yield return null;
        }
        islandFade = 1f;
        ApplyLevels();
    }

    /// <summary>The player's level of a channel, 0 to 1. Kept on the device, not in the save: a new game doesn't reset it.</summary>
    public static float GetLevel(AudioChannel channel) => PlayerPrefs.GetFloat("audio_" + channel, DefaultLevel);

    public static void SetLevel(AudioChannel channel, float level)
    {
        PlayerPrefs.SetFloat("audio_" + channel, Mathf.Clamp01(level));
        if (instance != null) instance.ApplyLevels();
    }

    /// <summary>The level the mute icon brings back. Kept like the level itself, so it survives a restart while muted.</summary>
    public static float GetLevelBeforeMute(AudioChannel channel) => PlayerPrefs.GetFloat("audio_" + channel + "_beforeMute", DefaultLevel);

    public static void SetLevelBeforeMute(AudioChannel channel, float level) => PlayerPrefs.SetFloat("audio_" + channel + "_beforeMute", level);

    /// <summary>One short effect at the level just set: unlike the music and the sea, effects aren't heard all the time.</summary>
    public static void PreviewEffects()
    {
        if (instance == null) return;
        foreach (var effect in instance.sounds)
            if (effect.sound == GameSound.Claim && effect.clips.Length > 0) instance.effects.PlayOneShot(effect.clips[0]);
    }

    private void ApplyLevels()
    {
        music.volume = musicFull * Gain(AudioChannel.Music) * islandFade;
        sea.volume = seaFull * Gain(AudioChannel.Nature) * islandFade;
        dolphins.volume = dolphinsFull * Gain(AudioChannel.Nature);
        effects.volume = effectsFull * Gain(AudioChannel.Effects);
        intro.volume = introFull * Gain(AudioChannel.Effects);
    }

    // Squared, because the ear hears a straight line as a slider that does all its work at the bottom.
    private static float Gain(AudioChannel channel)
    {
        float level = GetLevel(channel) / DefaultLevel;
        return level * level;
    }

    private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += RestartMusic;
    private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= RestartMusic;

    // A new output device (headphones, Bluetooth) can reset the audio system, which stops every source for good.
    private void RestartMusic(bool deviceWasChanged)
    {
        if (!islandPlays) return;
        if (!music.isPlaying) music.Play();
        if (!sea.isPlaying) sea.Play();
    }

    // What the mixer plays now is heard only after the device's buffers.
    private static float Latency
    {
        get
        {
            AudioSettings.GetDSPBufferSize(out int length, out int count);
            return (float)length * count / AudioSettings.outputSampleRate;
        }
    }

    /// <summary>The moment of the start animation's sound that is heard now, in the animation's seconds; -1 when it isn't playing.</summary>
    public static float IntroHeard => instance != null && instance.intro.isPlaying ? instance.intro.time - Latency : -1f;

    /// <summary>Starts the start animation's sound so that it is heard in step with the animation's own time.</summary>
    public static void PlayIntro(float time)
    {
        if (instance == null) return;
        instance.intro.time = time + Latency;
        instance.intro.Play();
    }

    /// <summary>A tap cut the start animation short: its sound leaves with the logo.</summary>
    public static void FadeIntro(float seconds)
    {
        if (instance != null) instance.StartCoroutine(instance.FadeIntroOut(seconds));
    }

    private IEnumerator FadeIntroOut(float seconds)
    {
        float from = intro.volume;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            intro.volume = from * (1f - t / seconds);
            yield return null;
        }
        intro.Stop();
        intro.volume = from;
    }

    /// <summary>Plays a short sound over the music. Silent while a save loads: a restored wave has already started.</summary>
    public static void Play(GameSound sound)
    {
        if (instance == null || GamePersistence.IsRestoring) return;
        if (sound == GameSound.VipArrive) instance.StartCoroutine(instance.PlayAfterWaveEnd(sound));
        else instance.PlayNow(sound, instance.effects);
    }

    /// <summary>A dolphin's splash or call, from its side of the picture. The leaps go on all game long, so only one in a while calls.</summary>
    public static void PlayDolphin(GameSound sound, Vector3 at)
    {
        if (instance == null || GameIntro.Playing) return;
        if (sound == GameSound.DolphinCall)
        {
            if (Time.unscaledTime < instance.nextCall) return;
            instance.nextCall = Time.unscaledTime + UnityEngine.Random.Range(CallRestMin, CallRestMax);
        }
        var cam = Camera.main;
        if (cam != null) instance.dolphins.panStereo = (cam.WorldToViewportPoint(at).x * 2f - 1f) * DolphinPan;
        instance.PlayNow(sound, instance.dolphins);
    }

    // A VIP arrives in the frame the wave ends, in no fixed order: let the wave's closing phrase finish first.
    private IEnumerator PlayAfterWaveEnd(GameSound sound)
    {
        do yield return null; while (Time.unscaledTime < waveEndOver);
        PlayNow(sound, effects);
    }

    private void PlayNow(GameSound sound, AudioSource source)
    {
        foreach (var effect in sounds)
        {
            if (effect.sound != sound || effect.clips.Length == 0) continue;
            // Several workers moved at once would stack the same clip into one loud hit.
            float gap = effect.playedAt < 0f ? RestTime : Time.unscaledTime - effect.playedAt;
            if (gap < RepeatGap) return;
            effect.playedAt = Time.unscaledTime;
            if (sound == GameSound.WaveEnd) waveEndOver = Time.unscaledTime + WaveEndPhrase;
            // The same sound again and again is what tires the ear: a quick repeat is quieter, a rested one is full.
            source.PlayOneShot(effect.clips[UnityEngine.Random.Range(0, effect.clips.Length)], Mathf.Lerp(RepeatVolume, 1f, gap / RestTime));
            return;
        }
    }
}
