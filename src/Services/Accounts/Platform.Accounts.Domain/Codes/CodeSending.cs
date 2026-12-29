using Platform.Domain;

namespace Platform.Accounts.Domain.Codes;

public enum CodeChannel
{
    WhatsApp,
    Sms,
    Email,
    Call,
}

public sealed record CodeSendingRequested(
    Guid EventId,
    DateTimeOffset OccurredAt,
    CodeRequestId RequestId,
    CodeChannel Channel) : DomainEvent(EventId, OccurredAt);

public sealed record ResendLimits(TimeSpan Wait, int Times, TimeSpan Lifetime);
