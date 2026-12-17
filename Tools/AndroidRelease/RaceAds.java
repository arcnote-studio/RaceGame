package com.arcnote.sky;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import com.unity3d.player.UnityPlayer;
import com.google.android.gms.ads.*;
import com.google.android.gms.ads.interstitial.*;
import com.google.android.ump.*;

// Called from Unity via AndroidJavaClass. The SDK and all fields except the
// volatile bridge flags live on the Android UI thread.
public final class RaceAds {
    private static final Handler ui = new Handler(Looper.getMainLooper());
    private static volatile boolean onMenu, showing, options, ready;
    private static boolean updated, updating, form, initializing, initialized, opened;
    private static int generation;
    private static long loadedAt;
    private static InterstitialAd ad;
    private static ConsentInformation consent;
    private static Activity activity() { return UnityPlayer.currentActivity; }
    private static boolean available(Activity a) {
        return a != null && !a.isFinishing() && !a.isDestroyed();
    }
    private static void trace(String stage, int code) {
        android.util.Log.i("SkyRaceAds", stage + " " + code);
    }

    public static boolean menu() {
        onMenu = true;
        return ui.post(() -> {
            Activity a = activity();
            if (!available(a) || updating || form || updated) return;
            try {
                updating = true;
                consent = UserMessagingPlatform.getConsentInformation(a);
                ConsentRequestParameters request = new ConsentRequestParameters.Builder()
                    .setTagForUnderAgeOfConsent(RaceAdConfig.CHILD).build();
                consent.requestConsentInfoUpdate(a, request, () -> {
                    updating = false;
                    updated = true;
                    refresh();
                    if (consent.getConsentStatus() == ConsentInformation.ConsentStatus.REQUIRED)
                        requestForm();
                }, error -> {
                    updating = false;
                    trace("consent", error.getErrorCode());
                    refresh();
                });
            } catch (RuntimeException e) { updating = false; trace("consent", -1); }
        });
    }

    private static void requestForm() {
        // The player may already have started a race by the time the form loads.
        if (!onMenu || !available(activity())) { updated = false; return; }
        try {
            UserMessagingPlatform.loadConsentForm(activity(), loaded -> {
                Activity a = activity();
                if (!onMenu || !available(a) || !a.hasWindowFocus() || form) {
                    updated = false;
                    return;
                }
                form = true;
                try { loaded.show(a, RaceAds::formClosed); }
                catch (RuntimeException e) { form = false; updated = false; }
            }, error -> { updated = false; trace("consent form", error.getErrorCode()); });
        } catch (RuntimeException e) { updated = false; }
    }

    private static void formClosed(FormError error) {
        form = false;
        if (error != null) { updated = false; trace("options", error.getErrorCode()); }
        refresh();
    }

    public static boolean needsOptions() { return options; }

    public static boolean privacy() {
        return ui.post(() -> {
            if (!available(activity()) || !options || form || showing) return;
            clear();
            form = true;
            try { UserMessagingPlatform.showPrivacyOptionsForm(activity(), RaceAds::formClosed); }
            catch (RuntimeException e) { form = false; trace("privacy", -1); }
        });
    }

    private static void refresh() {
        if (consent == null) return;
        options = consent.getPrivacyOptionsRequirementStatus() ==
            ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED;
        if (!available(activity()) || !consent.canRequestAds()) { clear(); return; }
        if (initialized) {
            if (!onMenu) load();
            return;
        }
        if (initializing) return;
        try {
            initializing = true;
            MobileAds.setRequestConfiguration(MobileAds.getRequestConfiguration().toBuilder()
                .setAgeRestrictedTreatment(RaceAdConfig.TREATMENT)
                .setMaxAdContentRating(RequestConfiguration.MAX_AD_CONTENT_RATING_G).build());
            MobileAds.initialize(activity().getApplicationContext(), status -> ui.post(() -> {
                initializing = false;
                initialized = true;
                if (!onMenu) load();
            }));
        } catch (RuntimeException e) { initializing = false; trace("init", -1); }
    }

    // Only preload during an actual race. Loading can never open an interstitial.
    public static boolean race() {
        onMenu = false;
        return ui.post(() -> {
            clear();
            if (!updating && !form) refresh();
        });
    }
    private static void clear() {
        generation++;
        ready = false;
        ad = null;
    }
    private static void load() {
        if (form || showing || onMenu || !available(activity()) ||
                consent == null || !consent.canRequestAds()) return;
        clear();
        final int ticket = generation;
        try {
            InterstitialAd.load(activity(), RaceAdConfig.UNIT, new AdRequest.Builder().build(),
                new InterstitialAdLoadCallback() {
                    @Override public void onAdLoaded(InterstitialAd value) {
                        if (ticket != generation || onMenu || form || !consent.canRequestAds()) return;
                        ad = value;
                        loadedAt = SystemClock.elapsedRealtime();
                        ready = true;
                        trace("loaded", 0);
                    }
                    @Override public void onAdFailedToLoad(LoadAdError e) {
                        if (ticket == generation) trace("load", e.getCode());
                    }
                });
        } catch (RuntimeException e) { trace("load", -1); }
    }

    public static boolean show() {
        if (!ready || showing || onMenu) return false;
        showing = true;
        if (!ui.post(RaceAds::present)) showing = false;
        return showing;
    }

    private static void present() {
        Activity a = activity();
        InterstitialAd current = ad;
        clear();
        final int ticket = generation;
        opened = false;
        if (!available(a) || !a.hasWindowFocus() || current == null || form || onMenu ||
                SystemClock.elapsedRealtime() - loadedAt > 3300000L ||
                consent == null || !consent.canRequestAds()) { showing = false; return; }
        try {
            current.setFullScreenContentCallback(new FullScreenContentCallback() {
                @Override public void onAdShowedFullScreenContent() {
                    if (ticket == generation) opened = true;
                }
                @Override public void onAdDismissedFullScreenContent() {
                    if (ticket == generation) showing = false;
                }
                @Override public void onAdFailedToShowFullScreenContent(AdError e) {
                    if (ticket == generation) showing = false;
                    trace("show", e.getCode());
                }
            });
            current.setImmersiveMode(true);
            current.show(a);
            // Recover if opening fails without a callback. Never time out an open ad.
            ui.postDelayed(() -> {
                if (ticket == generation && !opened) showing = false;
            }, 10000);
        } catch (RuntimeException e) { showing = false; trace("show", -1); }
    }
    public static boolean busy() { return showing; }
    private RaceAds() {}
}
