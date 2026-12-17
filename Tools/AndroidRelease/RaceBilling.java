package com.arcnote.sky;

import android.app.Activity;
import android.app.AlertDialog;
import android.os.Handler;
import android.os.Looper;
import android.util.Base64;
import com.android.billingclient.api.*;
import com.unity3d.player.UnityPlayer;
import java.nio.charset.StandardCharsets;
import java.security.KeyFactory;
import java.security.Signature;
import java.security.spec.X509EncodedKeySpec;
import java.util.Collections;
import java.util.List;
import static com.android.billingclient.api.BillingClient.BillingResponseCode.OK;
import static com.android.billingclient.api.BillingClient.ProductType.INAPP;

// One permanent entitlement. Only the Android UI thread changes the state.
// Epochs discard stale queries, e.g. an empty list returned after a purchase.
public final class RaceBilling {
    private static final String PRODUCT = "remove_ads";
    private static final String KEY = "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAygNEe0sO9U5+ZNYPZn0N4MgrdXjbUV2GApMbW0JR4Nmk5yPupSyl6fp1FCcUY+T/AttoOSO2mykwk2Dj4TceoJv76B2iiDOsqatcAjQqONmxJaLpRdQ1DJV+o3NJRSFmtbpBnsT5o8vIc+ibabXi/XZ2lIX2AgAosKXLQdWJ8DpqEUkdm4T07VufhlF4nLOwXphRLqLcnVJjxok7W/Wzn6L3S23KbXqu5H9nJ9ZopzcIDYk4/fFnwXf9SSyYYneQWvFwVbEZOpKopN3sOJAqbY/iwcwlsVVDY3peHaCtkvXTlwvJJO5BrygOBzKaq/h2x+hkDQdhKtFrGI3aupg7ZQIDAQAB";
    private static final int CHECK = 0, FREE = 1, BUY = 2, PENDING = 3, OWNED = 4, ERROR = 5, OFFER = 6;
    private static final Handler ui = new Handler(Looper.getMainLooper());
    private static BillingClient client;
    private static volatile int state = CHECK;
    private static int epoch;
    private static boolean connecting;
    private static ProductDetails details;
    private static String token;
    private static String acknowledging;

    public static int status() { return state; }
    static boolean free() { return state == FREE || state == OFFER; }
    private static void set(int value) {
        state = value;
        RaceAds.entitlementChanged();
    }
    private static boolean valid(Purchase purchase) {
        try {
            if (!"com.arcnote.skygunrace".equals(purchase.getPackageName()) ||
                    purchase.getPurchaseToken().isEmpty() || !purchase.getProducts().contains(PRODUCT)) return false;
            Signature signature = Signature.getInstance("SHA1withRSA");
            signature.initVerify(KeyFactory.getInstance("RSA").generatePublic(
                new X509EncodedKeySpec(Base64.decode(KEY, Base64.DEFAULT))));
            signature.update(purchase.getOriginalJson().getBytes(StandardCharsets.UTF_8));
            return signature.verify(Base64.decode(purchase.getSignature(), Base64.DEFAULT));
        } catch (Exception e) { return false; }
    }
    private static void acknowledge(Purchase p) {
        String id = p.getPurchaseToken();
        if (p.isAcknowledged() || id.equals(acknowledging)) return;
        acknowledging = id;
        try {
            client.acknowledgePurchase(AcknowledgePurchaseParams.newBuilder().setPurchaseToken(id).build(),
                result -> ui.post(() -> {
                    acknowledging = null;
                    if (result.getResponseCode() != OK && state == OWNED)
                        ui.postDelayed(() -> { if (state == OWNED) refresh(); }, 60000);
                }));
        } catch (RuntimeException e) { acknowledging = null; }
    }
    private static boolean handle(List<Purchase> items) {
        if (items == null) { set(ERROR); return true; }
        for (Purchase p : items) {
            if (!p.getProducts().contains(PRODUCT)) continue;
            ++epoch;
            if (p.getPurchaseState() == Purchase.PurchaseState.PENDING) set(PENDING);
            else if (p.getPurchaseState() == Purchase.PurchaseState.PURCHASED && valid(p)) {
                set(OWNED);
                acknowledge(p);
            } else set(ERROR);
            return true;
        }
        return false;
    }
    public static boolean refresh() {
        return ui.post(() -> {
            if (connecting || state == BUY) return;
            final int id = ++epoch;
            details = null;
            token = null;
            set(CHECK);
            ui.postDelayed(() -> {
                if (id == epoch && state == CHECK) {
                    ++epoch;
                    if (connecting) { client.endConnection(); client = null; connecting = false; }
                    set(ERROR);
                }
            }, 25000);
            try {
                if (client == null) {
                    client = BillingClient.newBuilder(UnityPlayer.currentActivity.getApplicationContext())
                        .enablePendingPurchases(PendingPurchasesParams.newBuilder().enableOneTimeProducts().build())
                        .enableAutoServiceReconnection()
                        .setListener((result, list) -> ui.post(() -> {
                            if (result.getResponseCode() == OK && handle(list)) return;
                            set(CHECK);
                            refresh();
                        })).build();
                }
                if (client.isReady()) { query(id); return; }
                connecting = true;
                client.startConnection(new BillingClientStateListener() {
                    @Override public void onBillingSetupFinished(BillingResult result) {
                        ui.post(() -> {
                            if (id != epoch) return;
                            connecting = false;
                            if (result.getResponseCode() == OK) query(id);
                            else set(ERROR);
                        });
                    }
                    @Override public void onBillingServiceDisconnected() {
                        ui.post(() -> { if (free()) set(ERROR); });
                    }
                });
            } catch (RuntimeException e) { connecting = false; set(ERROR); }
        });
    }
    private static void query(int id) {
        try {
            client.queryPurchasesAsync(QueryPurchasesParams.newBuilder().setProductType(INAPP).build(),
                (result, list) -> ui.post(() -> {
                    if (id != epoch) return;
                    if (result.getResponseCode() != OK) { set(ERROR); return; }
                    if (handle(list)) return;
                    set(FREE);
                    offer(id);
                }));
        } catch (RuntimeException e) { set(ERROR); }
    }
    private static void offer(int id) {
        QueryProductDetailsParams.Product product = QueryProductDetailsParams.Product.newBuilder()
            .setProductType(INAPP).setProductId(PRODUCT).build();
        try {
            client.queryProductDetailsAsync(QueryProductDetailsParams.newBuilder()
                .setProductList(Collections.singletonList(product)).build(), (result, data) -> ui.post(() -> {
                    if (id != epoch || state != FREE || result.getResponseCode() != OK) return;
                    for (ProductDetails item : data.getProductDetailsList()) {
                        if (!PRODUCT.equals(item.getProductId()) || item.getOneTimePurchaseOfferDetailsList() == null) continue;
                        for (ProductDetails.OneTimePurchaseOfferDetails o : item.getOneTimePurchaseOfferDetailsList()) {
                            if (!"JPY".equals(o.getPriceCurrencyCode()) || o.getPriceAmountMicros() != 550000000L ||
                                    o.getRentalDetails() != null || o.getPreorderDetails() != null) continue;
                            details = item;
                            token = o.getOfferToken();
                            state = OFFER;
                            return;
                        }
                    }
                }));
        } catch (RuntimeException ignored) { /* Catalog failure never launches checkout. */ }
    }
    public static boolean buy() {
        return ui.post(() -> {
            Activity a = UnityPlayer.currentActivity;
            if (state != OFFER || a == null || !a.hasWindowFocus() || details == null) return;
            ++epoch;
            set(BUY);
            try {
                new AlertDialog.Builder(a).setTitle("広告を非表示にする")
                    .setMessage("550円の1回限りの購入です。お子さまは保護者の方とご確認ください。")
                    .setNegativeButton("やめる", (d, i) -> set(OFFER))
                    .setOnCancelListener(d -> set(OFFER))
                    .setPositiveButton("Google Play へ", (d, i) -> launch(a)).show();
            } catch (RuntimeException e) { set(ERROR); }
        });
    }
    private static void launch(Activity a) {
        try {
            BillingFlowParams.ProductDetailsParams.Builder b = BillingFlowParams.ProductDetailsParams
                .newBuilder().setProductDetails(details);
            if (token != null && !token.isEmpty()) b.setOfferToken(token);
            BillingFlowParams flow = BillingFlowParams.newBuilder()
                .setProductDetailsParamsList(Collections.singletonList(b.build())).build();
            if (client.launchBillingFlow(a, flow).getResponseCode() == OK) {
                int id = epoch;
                ui.postDelayed(() -> {
                    if (id == epoch && state == BUY) { set(CHECK); refresh(); }
                }, 120000);
                return;
            }
        } catch (RuntimeException ignored) { }
        set(CHECK);
        refresh();
    }
    private RaceBilling() {}
}
