namespace Platform.Payments.Contracts.Events;

public sealed record PayoutPlaceAdded(
    Guid AccountId, string Way, string LastDigits, DateTimeOffset AddedAt, DateTimeOffset UsableAt);

public sealed record PayoutFinished(Guid PayoutId, Guid AccountId, long Paisa, bool IsSent, DateTimeOffset FinishedAt);
