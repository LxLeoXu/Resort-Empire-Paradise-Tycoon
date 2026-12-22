using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Stlačené tlačidlo sa zmenší na 96 %, vypnuté sa nehýbe.
[RequireComponent(typeof(Selectable))]
public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float PressedScale = 0.96f;

    private Selectable selectable;

    private void Awake() => selectable = GetComponent<Selectable>();
    private void OnDisable() => Release();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (selectable.IsInteractable())
            transform.localScale = Vector3.one * PressedScale;
    }

    public void OnPointerUp(PointerEventData eventData) => Release();
    public void OnPointerExit(PointerEventData eventData) => Release();

    private void Release() => transform.localScale = Vector3.one;
}
