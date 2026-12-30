using Platform.Domain;

namespace Platform.Payments.Domain.Checks;

public readonly record struct DifferenceId(Guid Value) : IEntityId<DifferenceId>
{
    public static DifferenceId From(Guid value) => new(value);
}

public enum DifferenceKind
{
    MissingInBook,
    MissingAtCompany,
    OtherAmount,
    MissingAtBank,
}

public static class CheckErrorCodes
{
    public const string Unknown = "daily_check.unknown";
    public const string AlreadyClosed = "daily_check.already_closed";
}

public sealed record Found(DifferenceKind Kind, string Reference, long BookPaisa, long OtherPaisa);

public sealed class Difference : AggregateRoot<DifferenceId>
{
    public Difference(DifferenceId id, DateOnly day, Found found, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(found);
        (Day, FoundAt) = (day, now);
        (Kind, Reference, BookPaisa, OtherPaisa) = found;
    }

    private Difference()
    {
    }

    public DateOnly Day { get; private set; }

    public DifferenceKind Kind { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public long BookPaisa { get; private set; }

    public long OtherPaisa { get; private set; }

    public DateTimeOffset FoundAt { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ClosedBy { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public Result Close(Guid member, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (ClosedAt is not null)
        {
            return new Error(CheckErrorCodes.AlreadyClosed, ErrorKind.Conflict);
        }

        (ClosedBy, Reason, ClosedAt) = (member, reason, now);
        return Result.Success();
    }
}
