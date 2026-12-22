using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One line of the settings window: a slider for a sound channel, its percentage and an icon that mutes it.</summary>
[RequireComponent(typeof(Slider))]
public sealed class VolumeSlider : MonoBehaviour, IPointerUpHandler
{
    private const float DimmedIcon = 0.4f;

    [SerializeField] private AudioChannel channel;
    [SerializeField] private TMP_Text percent;
    [Tooltip("Ikona vľavo: ťuknutie zvuk vypne a znova zapne.")]
    [SerializeField] private Button muteButton;
    [SerializeField] private Image icon;
    [Tooltip("Prečiarknutie ikony, keď je zvuk vypnutý.")]
    [SerializeField] private GameObject mutedMark;

    private Slider slider;
    private float beforeMute;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.onValueChanged.AddListener(OnChanged);
        muteButton.onClick.AddListener(ToggleMute);
    }

    private void OnEnable()
    {
        float level = GameAudio.GetLevel(channel);
        beforeMute = level > 0f ? level : GameAudio.GetLevelBeforeMute(channel);
        slider.SetValueWithoutNotify(level * slider.maxValue);
        Show();
    }

    private void OnChanged(float value)
    {
        GameAudio.SetLevel(channel, value / slider.maxValue);
        Show();
    }

    public void OnPointerUp(PointerEventData eventData) => Settle();

    private void ToggleMute()
    {
        slider.value = slider.value > 0f ? 0f : beforeMute * slider.maxValue;
        Settle();
    }

    // The finger is off: remember the level, and let the player hear it.
    private void Settle()
    {
        bool muted = slider.value <= 0f;
        if (!muted) beforeMute = slider.value / slider.maxValue;
        GameAudio.SetLevelBeforeMute(channel, beforeMute);
        PlayerPrefs.Save();
        if (!muted && channel == AudioChannel.Effects) GameAudio.PreviewEffects();
    }

    private void Show()
    {
        bool muted = slider.value <= 0f;
        percent.text = $"{Mathf.RoundToInt(slider.normalizedValue * 100f)}%";
        icon.color = new Color(1f, 1f, 1f, muted ? DimmedIcon : 1f);
        mutedMark.SetActive(muted);
    }
}
