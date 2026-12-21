using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Taps when its button is clicked. GameAudio adds it to every button while the game runs.</summary>
public sealed class ButtonTapSound : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    private Button button;
    private bool pressed;

    private void Awake() => button = GetComponent<Button>();

    // Read on the way down: Claim switches its button off inside onClick, which runs before this OnPointerClick.
    public void OnPointerDown(PointerEventData eventData) => pressed = button.IsInteractable();

    public void OnPointerClick(PointerEventData eventData)
    {
        if (pressed && eventData.button == PointerEventData.InputButton.Left) GameAudio.Play(GameSound.Tap);
    }
}
