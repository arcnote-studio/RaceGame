#if UNITY_ANDROID && !UNITY_EDITOR && SGR_ANDROID_ADS
using System;
using System.Collections;
using UnityEngine;

// Androidのみ。広告の通信、同意画面、表示の成否はAndroidのUIスレッドで処理する。
internal static class AndroidRaceAds
{
    const string Bridge = "com.arcnote.sky.RaceAds";
    internal const string PrivacyUrl = "https://arcnote-studio.github.io/RaceGame/privacy/";

    static bool Send(string method)
    {
        try
        {
            using var bridge=new AndroidJavaClass(Bridge);
            return bridge.CallStatic<bool>(method);
        }
        catch (AndroidJavaException)
        {
            Debug.LogWarning("Android ad service unavailable: "+method);
            return false;
        }
    }

    internal static void EnterMenu() => Send("menu");
    internal static void Preload() => Send("race");
    internal static bool NeedsOptions() => Send("needsOptions");
    internal static void AgeGroup() => Send("ageGroup");
    internal static void Privacy() => Send("privacy");

    internal static bool TryShow(GameBootstrap game,Action resume)
    {
        if(!Application.isFocused || !Send("show")) return false;
        game.StartCoroutine(WaitForClose(resume));
        return true;
    }

    static IEnumerator WaitForClose(Action resume)
    {
        // Googleの全画面Activityが閉じてアプリに戻ってから、次レースへ一度だけ進む。
        yield return null;
        while(!Application.isFocused || Send("busy")) yield return null;
        resume();
    }
}
#endif
