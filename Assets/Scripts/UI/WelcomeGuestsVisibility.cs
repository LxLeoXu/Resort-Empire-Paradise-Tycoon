using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
[RequireComponent(typeof(CanvasGroup))]
public class WelcomeGuestsVisibility : MonoBehaviour
{
    private WaveSession session;
    private CanvasGroup canvasGroup;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
    }

    private void Start()
    {
        var manager = FindFirstObjectByType<WaveManager>();
        session = manager != null ? manager.Session : null;
        if (session != null) session.StateChanged += Refresh;
        Refresh();
    }

    private void OnEnable()
    {
        if (session == null) return;
        session.StateChanged -= Refresh;
        session.StateChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (session != null) session.StateChanged -= Refresh;
    }

    private void Refresh()
    {
        bool visible = session == null || session.State != WaveState.Running;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.blocksRaycasts = visible;
        canvasGroup.interactable = visible;
    }
}
