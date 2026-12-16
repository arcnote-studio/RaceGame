#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
using System;
using System.Collections.Concurrent;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

// GO後にテスト用の広告ユニットを設定。空欄のままでは両サービスとも開始しない。
internal sealed class RaceSales : MonoBehaviour
{
    static readonly string UnitId = "";
    internal static RaceSales Current { get; private set; }
    internal readonly AdRemoval Rights = new AdRemoval();
    internal PlayRemoval Store { get; private set; }

    readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();
    GameBootstrap game;
    InterstitialAd ready, showing;
    Action resume;
    bool requested, consent, initialized, initializing, loading, form, opened, paused, loadForRace;
    double loadedAt, requestedAt;
    int request;
    static double Now => Time.realtimeSinceStartupAsDouble;
    bool Foreground => !paused && Application.isFocused;
    bool InMenu => Foreground && game && !game.ChangingScene &&
        game.phase == GameBootstrap.Phase.Select;
    internal bool NeedsPrivacy => ConsentInformation.PrivacyOptionsRequirementStatus ==
        PrivacyOptionsRequirementStatus.Required;

    internal static void Bind(GameBootstrap owner)
    {
        if (string.IsNullOrWhiteSpace(UnitId)) return;
        if (!Current)
        {
            Current = new GameObject(nameof(RaceSales)).AddComponent<RaceSales>();
            DontDestroyOnLoad(Current.gameObject);
            try
            {
                Current.Store = new PlayRemoval(Current.Rights);
                Current.Store.Refresh();
            }
            catch (Exception) { Current.Rights.Failed(); }
        }
        Current.game = owner;
        Current.requested = false;
        Current.loadForRace = true;
    }

    // Consent UI is allowed only in a menu. A late response cannot open it during a race.
    void ConsentReady()
    {
        if (!InMenu || !Rights.CanAdvertise) { requested = false; return; }
        form = true;
        ConsentForm.LoadAndShowConsentFormIfRequired(error => queue.Enqueue(() =>
        {
            form = false;
            consent = error == null && ConsentInformation.CanRequestAds();
        }));
    }

    internal void Privacy()
    {
        if (form || !InMenu || !NeedsPrivacy) return;
        consent = false;
        form = true;
        Discard();
        try
        {
            ConsentForm.ShowPrivacyOptionsForm(error => queue.Enqueue(() =>
            {
                form = false;
                consent = error == null && ConsentInformation.CanRequestAds();
            }));
        }
        catch (Exception) { form = false; }
    }

    void Preload()
    {
        if (!Foreground || !Rights.CanAdvertise || !consent || !initialized || form ||
            loading || showing != null || !ConsentInformation.CanRequestAds()) return;
        if (ready != null && Now - loadedAt < 3300 && ready.CanShowAd()) return;
        Discard();
        int ticket = request;
        loading = true;
        requestedAt = Now;
        try
        {
            InterstitialAd.Load(UnitId, new AdRequest(), (ad, error) => queue.Enqueue(() =>
            {
                if (ticket != request) { ad?.Destroy(); return; }
                loading = false;
                if (error != null || !Rights.CanAdvertise || !consent)
                {
                    ad?.Destroy();
                    return;
                }
                ready = ad;
                loadedAt = Now;
                // No Show here. A load finishing after a skipped exit must never interrupt play.
            }));
        }
        catch (Exception) { loading = false; }
    }

    void Discard()
    {
        request++;
        loading = false;
        var ad = ready;
        ready = null;
        ad?.Destroy();
    }

    internal bool TryShow(Action next)
    {
        if (ready == null || !Foreground || !Rights.CanAdvertise || !consent || form ||
            !ConsentInformation.CanRequestAds() || Now - loadedAt >= 3300 ||
            !ready.CanShowAd() || showing != null || resume != null) return false;
        var ad = ready;
        ready = null;
        showing = ad;
        opened = false;
        requestedAt = Now;
        resume = next;
        try
        {
            ad.OnAdFullScreenContentOpened += () => queue.Enqueue(() =>
            {
                if (showing == ad) opened = true;
            });
            ad.OnAdFullScreenContentClosed += () => queue.Enqueue(() => Closed(ad));
            ad.OnAdFullScreenContentFailed += _ => queue.Enqueue(() => Closed(ad));
            ad.Show();
        }
        catch (Exception) { Closed(ad); }
        return true;
    }

    void Closed(InterstitialAd ad)
    {
        if (showing != ad) return;
        showing = null;
        ad.Destroy();
    }

    void OnApplicationPause(bool value)
    {
        paused = value;
        if (!value && Store != null && showing == null && !form && Store.CanRestore) Store.Refresh();
    }

    void Update()
    {
        while (queue.TryDequeue(out var run))
        {
            try { run(); }
            catch (Exception) { consent = form = false; }
        }
        Store?.Tick();
        if (!Foreground) return;
        // Only a failed opening can time out. Never advance on a timer during a visible ad.
        if (showing != null && !opened && Now - requestedAt > 10) Closed(showing);
        if (resume != null && showing == null)
        {
            var leave = resume;
            resume = null;
            leave();
            return;
        }
        if (((ready != null || loading) && !Rights.CanAdvertise) || (loading && Now - requestedAt > 30))
            Discard();
        if (!Rights.CanAdvertise || form || showing != null) return;
        if (!requested && !consent && InMenu)
        {
            requested = true;
            try
            {
                ConsentInformation.Update(new ConsentRequestParameters(), error =>
                    queue.Enqueue(() => { if (error == null) ConsentReady(); }));
            }
            catch (Exception) { consent = false; }
        }
        if (consent && !initializing && !initialized)
        {
            initializing = true;
            try
            {
                MobileAds.Initialize(status => queue.Enqueue(() =>
                {
                    initialized = status != null;
                }));
            }
            catch (Exception) { consent = false; }
        }
        if (initialized && consent && loadForRace && game && !game.Practice && !game.ChangingScene &&
            (game.phase == GameBootstrap.Phase.Countdown || game.phase == GameBootstrap.Phase.Race))
        {
            loadForRace = false;
            Preload();
        }
    }
}
#endif
