using System.Collections.Generic;
using UnityEngine;

public class ModalWindow : MonoBehaviour
{
    [Tooltip("Kým je okno otvorené, hra (aj vlna) stojí.")]
    [SerializeField] bool pausesGame;

    static readonly HashSet<ModalWindow> pausing = new HashSet<ModalWindow>();

    static readonly HashSet<ModalWindow> open = new();
    private static int transitionUntil = -1;
    private static ClaimRewards claim;

    // S9 opens one frame after S5 closes. Reserve that frame for the transition.
    public static void ReserveTransition() => transitionUntil = Time.frameCount + 1;

    public static bool CanShowBetweenWaves(WaveSession session, bool finishingVip = false)
    {
        if (GamePersistence.IsPaused || GamePersistence.IsRestoring ||
            session?.State == WaveState.Running || S4FigmaResultsUI.IsShowing || Time.frameCount <= transitionUntil) return false;
        foreach (var window in open)
        {
            // S7 closes synchronously on VipCompleted.
            if (!finishingVip || window.GetComponentInChildren<S7_VipRequestBoardUI>(true) == null)
                return false;
        }
        if (session?.State == WaveState.Result)
        {
            if (claim == null) claim = ClaimRewards.FindOrdinaryClaim();
            if (claim != null && !claim.HasClaimedWave(session.WaveNumber)) return false;
        }
        return !VipGuestCardUI.IsShowing && !S8VipFigmaPanel.IsShowing;
    }

    public static bool AnyPausing => pausing.Count > 0;

    public void Open()  => gameObject.SetActive(true);
    public void Close() => gameObject.SetActive(false);

    void OnEnable()
    {
        open.Add(this);
        if (pausesGame) pausing.Add(this);
    }

    void OnDisable()
    {
        open.Remove(this);
        pausing.Remove(this);
    }
}

// Jediné miesto, ktoré zastavuje hru kvôli oknám. Vytvorí sa samo po spustení.
public sealed class ModalPause : MonoBehaviour
{
    float scaleBefore = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("ModalPause").AddComponent<ModalPause>().gameObject);

    void LateUpdate()
    {
        // Pauzu aplikácie a načítanie uloženej hry rieši GamePersistence
        if (GamePersistence.IsPaused || GamePersistence.IsRestoring) return;

        if (ModalWindow.AnyPausing)
        {
            if (Time.timeScale > 0f)
            {
                scaleBefore = Time.timeScale;
                Time.timeScale = 0f;
            }
        }
        else if (Time.timeScale == 0f)
        {
            // Opraví aj nulu, ktorá sa mohla uložiť počas otvoreného okna
            Time.timeScale = scaleBefore;
        }
    }
}