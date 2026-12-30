namespace Platform.Orders.Contracts.Events;

public sealed record OrderParts(long Price, long CompanyPart, long Fee, long Tip, long FineCredit);

public sealed record CollectedFine(Guid FineId, long Paisa, Guid? GoesTo, long SharePaisa);

public sealed record OrderFinished(
    string Kind,
    Guid OrderId,
    Guid EarnerId,
    Guid PayerId,
    DateTimeOffset FinishedAt,
    bool IsCash,
    OrderParts Parts,
    IReadOnlyList<CollectedFine> Fines,
    Guid? CampaignId,
    bool WaitsForCheck);

public sealed record OrderCleared(string Kind, Guid OrderId);

public sealed record OrderRefused(string Kind, Guid OrderId);

public sealed record RewardGiven(Guid RewardId, Guid EarnerId, long Paisa, DateTimeOffset GivenAt);

public sealed record EarnerFined(Guid FineId, Guid EarnerId, long Paisa, DateTimeOffset GivenAt);

public sealed record EarnerFineRemoved(Guid FineId, Guid EarnerId);
