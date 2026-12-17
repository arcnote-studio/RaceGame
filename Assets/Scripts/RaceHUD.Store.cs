#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
using UnityEngine;

public partial class RaceHUD
{
    // Only the select menu. No purchase prompts in the race, pause, or results.
    bool StoreVisible => game.phase == GameBootstrap.Phase.Select && RaceSales.Current != null;
    bool storeTab;
    Rect StoreBack => Box(.514f, .617f, .411f, .132f);
    Rect StoreBuy => Box(.075f, .401f, .85f, .149f);
    Rect StoreRefresh => Box(.075f, .617f, .411f, .132f);

    bool StoreInput()
    {
        if (!StoreVisible) return false;
        if (!storeTab)
        {
            if (!Hit(OptionRow(2))) return false;
            storeTab = true;
            return true;
        }
        if (Hit(StoreBack)) { storeTab=false; return true; }
        var sales = RaceSales.Current;
        var store = sales.Store;
        if (Hit(StoreBuy) && store != null && store.Available) store.Buy();
        else if (Hit(StoreRefresh) && store != null && store.CanRestore) store.Refresh();
        return true;
    }

    void DrawStore()
    {
        var sales = RaceSales.Current;
        var store = sales.Store;
        bool available = store != null && store.Available;
        string label = sales.Rights.Status switch {
            AdRemoval.State.Owned => "購入済み　広告なし",
            AdRemoval.State.Checking => "購入履歴を確認中",
            AdRemoval.State.Deferred => "お支払いの承認待ち",
            AdRemoval.State.Buying => "購入手続き中",
            AdRemoval.State.Free when available => "広告を非表示にする　" + store.Price,
            _ => "ストアを確認できません"
        };
        Text(OptionRow(0), "1回の購入でレース後の広告をなくします", .041f, Frost, true, TextAnchor.MiddleCenter);
        Button(StoreBuy, label, available, .045f, available);
        Button(StoreRefresh, "購入を復元", false, .039f, store != null && store.CanRestore);
        Button(StoreBack,"もどる");
    }
}
#endif
