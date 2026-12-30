namespace Platform.Payments.Application.Ways;

public enum OrderBook
{
    Orders,
    Sales,
    Debt,
}

public sealed record PayWay(string Key, string Icon)
{
    public bool Pays { get; init; }

    public bool ByHand { get; init; }

    public bool Receives { get; init; }

    public bool CanSave { get; init; }

    public string? Number { get; init; }

    public IReadOnlyList<string> Fields { get; init; } = [];
}

public sealed record OrderKind(string Key, OrderBook Books)
{
    public bool ByHand { get; init; }
}

public interface IPayWays
{
    IReadOnlyList<PayWay> All { get; }

    IReadOnlyList<OrderKind> Orders { get; }

    PayWay? Find(string? key);

    bool IsNumber(PayWay way, string? number);
}
