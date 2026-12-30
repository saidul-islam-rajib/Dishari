namespace Platform.Orders.Contracts.Events;

public sealed record OrderParts(long Price, long CompanyPart, long Fee, long Tip);

public sealed record OrderFinished(
    string Kind,
    Guid OrderId,
    Guid EarnerId,
    Guid PayerId,
    DateTimeOffset FinishedAt,
    bool IsCash,
    OrderParts Parts,
    Guid? CampaignId,
    bool WaitsForCheck);

public sealed record OrderCleared(string Kind, Guid OrderId);

public sealed record OrderRefused(string Kind, Guid OrderId);

public sealed record RewardGiven(Guid RewardId, Guid EarnerId, long Paisa, DateTimeOffset GivenAt);
