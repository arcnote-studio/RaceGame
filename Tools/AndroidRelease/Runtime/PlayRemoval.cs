#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Security;

// このゲームの非消費型商品は1点。各シーンから同じインスタンスを使用する。
internal sealed class PlayRemoval
{
    readonly StoreController store;
    readonly AdRemoval rights;
    Product item;
    bool connected, busy;
    double deadline;

    public PlayRemoval(AdRemoval rights)
    {
        this.rights = rights;
        store = UnityIAPServices.StoreController();
        store.OnStoreConnected += Connected;
        store.OnStoreDisconnected += _ => { connected = false; Fail(); };
        store.OnProductsFetched += Products;
        store.OnProductsFetchFailed += _ => Fail();
        store.OnPurchasesFetched += OrdersFetched;
        store.OnPurchasesFetchFailed += _ => Fail();
        store.OnPurchasePending += Deliver;
        store.OnPurchaseConfirmed += order => { if (order is FailedOrder) Fail(); };
        store.OnPurchaseDeferred += order => { if (Matches(order)) rights.Deferred(); };
        store.OnPurchaseFailed += _ => Refresh();
        // 履歴と同じ注文の二重処理を避け、未確認の注文は OrdersFetched 内で処理。
        store.ProcessPendingOrdersOnPurchasesFetched(false);
    }

    public string Price => item?.metadata?.isoCurrencyCode == "JPY"
        ? item.metadata.localizedPrice.ToString("0") + "円" : item?.metadata?.localizedPriceString;
    public bool Available => !busy && item != null && item.availableToPurchase &&
        !string.IsNullOrEmpty(Price) && rights.CanBuy(item.metadata.isoCurrencyCode, item.metadata.localizedPrice);
    public bool CanRestore => !busy && rights.Status != AdRemoval.State.Buying;

    public async void Refresh()
    {
        if (busy) return;
        busy = true;
        rights.Check();
        deadline = Time.realtimeSinceStartupAsDouble + 25;
        try
        {
            if (connected) LoadProduct();
            else await store.Connect();
        }
        catch (Exception) { Fail(); }
    }

    public void Tick()
    {
        if (busy && Time.realtimeSinceStartupAsDouble >= deadline) Fail();
    }

    void Connected()
    {
        connected = true;
        if (!busy) Refresh();
        else LoadProduct();
    }

    void LoadProduct()
    {
        try
        {
            store.FetchProducts(new List<ProductDefinition> {
                new ProductDefinition(AdRemoval.ProductId, ProductType.NonConsumable)
            });
        }
        catch (Exception) { Fail(); }
    }

    void Products(List<Product> products)
    {
        item = products.Find(p => p.definition.id == AdRemoval.ProductId &&
                                  p.definition.type == ProductType.NonConsumable);
        if (item == null) { Fail(); return; }
        try { store.FetchPurchases(); }
        catch (Exception) { Fail(); }
    }

    public void Buy()
    {
        if (!Available || !rights.BeginPurchase(item.metadata.isoCurrencyCode, item.metadata.localizedPrice)) return;
        try { store.PurchaseProduct(item); }
        catch (Exception) { Fail(); }
    }

    static bool Matches(Order order) => order.CartOrdered.Items().Any(i =>
        i.Product.definition.id == AdRemoval.ProductId && i.Product.definition.type == ProductType.NonConsumable);

    bool Verified(Order order)
    {
        try
        {
            var check = new CrossPlatformValidator(GooglePlayTangle.Data(), Application.identifier);
            return check.Validate(order.Info.Receipt).OfType<GooglePlayReceipt>().Any(r =>
                r.productID == AdRemoval.ProductId && r.purchaseState == GooglePurchaseState.Purchased);
        }
        catch (Exception) { return false; }
    }

    void Deliver(PendingOrder order)
    {
        if (!Matches(order)) return;
        if (!rights.Grant(AdRemoval.ProductId, Verified(order))) { Fail(); return; }
        // 署名確認と広告停止が済んだ注文だけを確定。未確定なら次回の照会で再送される。
        try { store.ConfirmPurchase(order); }
        catch (Exception) { /* 購入者には引き続き広告を出さない */ }
    }

    void OrdersFetched(Orders orders)
    {
        busy = false;
        foreach (var order in orders.PendingOrders) Deliver(order);
        foreach (var order in orders.ConfirmedOrders)
            if (Matches(order) && !rights.Grant(AdRemoval.ProductId, Verified(order))) Fail();
        if (orders.DeferredOrders.Any(Matches)) rights.Deferred();
        rights.NoPurchase();
    }

    void Fail()
    {
        busy = false;
        rights.Failed();
    }
}
#endif
