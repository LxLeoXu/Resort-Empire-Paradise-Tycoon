using UnityEngine;

public sealed class BackgroundAudioMute : MonoBehaviour
{
    private bool paused;
    private bool focused = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (FindFirstObjectByType<BackgroundAudioMute>() != null) return;
        var host = new GameObject(nameof(BackgroundAudioMute));
        host.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(host);
        host.AddComponent<BackgroundAudioMute>();
    }

    private void OnApplicationPause(bool pause)
    {
        paused = pause;
        Apply();
    }

    private void OnApplicationFocus(bool focus)
    {
        focused = focus;
        Apply();
    }

    private void OnDestroy() => AudioListener.pause = false;

    private void Apply() => AudioListener.pause = paused || (!focused && !Application.isEditor);
}
