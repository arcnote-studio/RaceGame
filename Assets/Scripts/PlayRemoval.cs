#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
using System;
using UnityEngine;

// Google Play Billing lives on the UI thread. Unity mirrors the verified state only.
internal sealed class PlayRemoval
{
    readonly AdRemoval rights;
    readonly AndroidJavaClass bridge = new AndroidJavaClass("com.arcnote.sky.RaceBilling");
    double next;
    bool offer;

    public PlayRemoval(AdRemoval rights) => this.rights = rights;
    public string Price => AdRemoval.Yen + "円";
    public bool Available => offer && rights.CanBuy("JPY", AdRemoval.Yen);
    public bool CanRestore => rights.Status != AdRemoval.State.Buying && rights.Status != AdRemoval.State.Checking;

    public void Refresh()
    {
        rights.Check();
        Send("refresh");
    }

    public void Buy()
    {
        if (Available && rights.BeginPurchase("JPY", AdRemoval.Yen)) Send("buy");
    }

    void Send(string operation)
    {
        offer = false;
        next = Time.realtimeSinceStartupAsDouble + .25;
        try { if (!bridge.CallStatic<bool>(operation)) rights.Failed(); }
        catch (AndroidJavaException) { rights.Failed(); }
    }

    public void Tick()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (now < next) return;
        next = now + .25;
        int status;
        try { status = bridge.CallStatic<int>("status"); }
        catch (AndroidJavaException) { status = -1; }
        offer = status == 6;
        rights.Sync(status);
    }
}
#endif
