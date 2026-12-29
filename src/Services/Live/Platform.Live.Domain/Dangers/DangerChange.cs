namespace Platform.Live.Domain.Dangers;

public sealed class DangerChange
{
    public required DangerId DangerId { get; init; }

    public required int Version { get; init; }

    public required Guid Operation { get; init; }

    public required DangerChangeKind Kind { get; init; }

    public required DangerFacts Facts { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }

    public required Guid? ChangedBy { get; init; }

    public string? Reason { get; init; }

    public static DangerChange From(DangerChanged changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        return new DangerChange
        {
            DangerId = changed.DangerId,
            Version = changed.Version,
            Operation = changed.Stamp.Operation,
            Kind = changed.Kind,
            Facts = changed.Facts,
            ChangedAt = changed.Stamp.At,
            ChangedBy = changed.Stamp.By,
            Reason = changed.Stamp.Reason,
        };
    }
}
