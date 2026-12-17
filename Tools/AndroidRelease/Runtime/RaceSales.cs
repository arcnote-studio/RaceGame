#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
using System;
using UnityEngine;

// Optional billing module. AdMob and consent stay in the Android bridge.
internal sealed class RaceSales : MonoBehaviour
{
    internal static RaceSales Current { get; private set; }
    internal static bool CanAdvertise => Current && Current.Rights.CanAdvertise;
    internal readonly AdRemoval Rights=new AdRemoval();
    internal PlayRemoval Store { get; private set; }

    internal static void Bind()
    {
        if (Current) return;
        Current=new GameObject(nameof(RaceSales)).AddComponent<RaceSales>();
        DontDestroyOnLoad(Current.gameObject);
        try
        {
            Current.Store=new PlayRemoval(Current.Rights);
            Current.Store.Refresh();
        }
        catch (Exception) { Current.Rights.Failed(); }
    }

    void Update() => Store?.Tick();

    void OnApplicationPause(bool paused)
    {
        if (!paused && Store != null && Store.CanRestore) Store.Refresh();
    }
}
#endif
