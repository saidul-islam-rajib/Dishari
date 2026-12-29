namespace Platform.Application;

public sealed record AuditSubject(string Action, string Target, string? Reason)
{
    public const int MaximumReasonLength = 500;

    public bool NeedsReason { get; init; } = true;
}

public interface IAudited
{
    AuditSubject Audit { get; }
}

public interface IReservesWork;

public interface IAuditedResult
{
    string AuditTarget { get; }
}

public sealed record AuditRecord(
    Guid Id,
    DateTimeOffset At,
    Guid By,
    string Action,
    string Target,
    string? Reason,
    IReadOnlyList<string> Failures);

public interface IAuditTrail
{
    Task AddAsync(AuditRecord record, CancellationToken cancellationToken);

    Task AddSeparatelyAsync(AuditRecord record, CancellationToken cancellationToken);
}
