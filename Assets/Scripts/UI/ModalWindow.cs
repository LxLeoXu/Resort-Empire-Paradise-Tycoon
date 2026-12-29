using System.Collections.Generic;
using UnityEngine;

public class ModalWindow : MonoBehaviour
{
    [Tooltip("Kým je okno otvorené, hra (aj vlna) stojí.")]
    [SerializeField] bool pausesGame;

    static readonly HashSet<ModalWindow> pausing = new HashSet<ModalWindow>();

    public static bool AnyPausing => pausing.Count > 0;

    public void Open()  => gameObject.SetActive(true);
    public void Close() => gameObject.SetActive(false);

    void OnEnable()
    {
        if (pausesGame) pausing.Add(this);
    }

    void OnDisable() => pausing.Remove(this);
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