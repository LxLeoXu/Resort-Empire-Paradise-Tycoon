using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem; // Android Back = kláves Escape v Input Systeme
using UnityEngine.UI;

/// <summary>
/// Android Back: zavrie najvrchnejšie otvorené okno tak, ako ťuk mimo neho (jeho tlačidlo Overlay), panel
/// Sudden rush ako Ignore. Keď nie je čo zavrieť, otvorí okno Ukončiť hru a ďalší Back ho zavrie.
/// Počas tutoriálu a dennej odmeny Back nerobí nič (tutoriál vedie hráča sám, odmena má len Claim).
/// </summary>
public class BackButtonHandler : MonoBehaviour
{
    [SerializeField] ModalWindow quitModal;
    [Tooltip("Meno tlačidla, ktorým sa okno zatvára ťukom mimo neho.")]
    [SerializeField] string outsideTapButtonName = "Overlay";

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            OnBack();
    }

    public void OnBack()
    {
        var tutorial = FirstPlayTutorial.Instance;
        if (tutorial != null && tutorial.IsActive) return;
        if (DailyRewardOpen()) return;

        if (quitModal != null && quitModal.gameObject.activeInHierarchy)
        {
            quitModal.Close();
            return;
        }

        if (CloseTopWindow()) return;

        var needsPanel = FindFirstObjectByType<WaveNeedsPanel>();
        if (needsPanel != null && needsPanel.TryCollapsePanel()) return;

        if (quitModal != null) quitModal.Open();
    }

    bool CloseTopWindow()
    {
        Button topButton = null;
        SuddenRushPanel topRush = null;
        int topOrder = int.MinValue;

        var seen = new HashSet<GameObject>();
        foreach (var window in FindObjectsByType<ModalWindow>(FindObjectsSortMode.None))
        {
            if (window == quitModal || !seen.Add(window.gameObject)) continue;
            var button = OutsideTapButton(window.transform);
            if (button == null) continue;
            int order = SortingOrder(window.transform);
            if (order <= topOrder) continue;
            topOrder = order;
            topButton = button;
        }

        foreach (var rush in FindObjectsByType<SuddenRushPanel>(FindObjectsSortMode.None))
        {
            if (!rush.IsOpen) continue;
            int order = SortingOrder(rush.transform);
            if (order <= topOrder) continue;
            topOrder = order;
            topButton = null;
            topRush = rush;
        }

        if (topRush != null)
        {
            topRush.Ignore();
            return true;
        }
        if (topButton != null)
        {
            topButton.onClick.Invoke();
            return true;
        }
        return false;
    }

    // Denná odmena nie je ModalWindow a kreslí sa nad všetkým: pod ňou nesmie Back nič zavrieť
    static bool DailyRewardOpen()
    {
        foreach (var window in FindObjectsByType<DailyRewardWindow>(FindObjectsSortMode.None))
        {
            if (window.IsOpen) return true;
        }
        return false;
    }

    Button OutsideTapButton(Transform window)
    {
        foreach (var button in window.GetComponentsInChildren<Button>())
        {
            if (button.name == outsideTapButtonName && button.IsInteractable()) return button;
        }
        return null;
    }

    // Okno s vyšším sortingOrder svojho canvasu je nakreslené navrchu
    static int SortingOrder(Transform t)
    {
        for (var canvas = t.GetComponentInParent<Canvas>(); canvas != null;
             canvas = canvas.transform.parent != null ? canvas.transform.parent.GetComponentInParent<Canvas>() : null)
        {
            if (canvas.overrideSorting || canvas.isRootCanvas) return canvas.sortingOrder;
        }
        return 0;
    }
}
