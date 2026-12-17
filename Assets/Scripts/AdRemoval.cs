// 起動時は購入履歴が分かるまで広告を禁止。端末のフラグだけで購入扱いにしない。
internal sealed class AdRemoval
{
    public const int Yen = 550;
    public const string ProductId = "remove_ads";
    public enum State { Checking, Free, Buying, Deferred, Owned, Unavailable }
    public State Status { get; private set; } = State.Checking;

    public bool CanAdvertise => Status == State.Free;
    public bool CanBuy(string currency, decimal price) =>
        Status == State.Free && currency == "JPY" && price == Yen;

    public bool BeginPurchase(string currency, decimal price)
    {
        if (!CanBuy(currency, price)) return false;
        Status = State.Buying;
        return true;
    }

    // Matches RaceBilling.status(). Unknown values fail closed.
    public void Sync(int value)
    {
        Status = value switch {
            0 => State.Checking, 1 => State.Free, 2 => State.Buying, 3 => State.Deferred,
            4 => State.Owned, 6 => State.Free, _ => State.Unavailable
        };
    }
    public void Check() => Status = State.Checking;
    public void Failed()
    {
        if (Status != State.Owned) Status = State.Unavailable;
    }
    public void Deferred()
    {
        if (Status != State.Owned) Status = State.Deferred;
    }
    public void NoPurchase()
    {
        // 再照会直前の履歴が遅れて返ってきても、決済中・購入済みを上書きしない。
        if (Status == State.Checking) Status = State.Free;
    }
    public bool Grant(string product, bool verified)
    {
        if (product != ProductId || !verified) return false;
        Status = State.Owned;
        return true;
    }
}
