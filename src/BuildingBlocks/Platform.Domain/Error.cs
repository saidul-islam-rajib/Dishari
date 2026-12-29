namespace Platform.Domain;

public sealed record Error
{
    private static readonly IReadOnlyDictionary<string, object> _noDetails = new Dictionary<string, object>();

    public Error(
        string code,
        ErrorKind kind,
        string? field = null,
        IReadOnlyDictionary<string, object>? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
        Kind = kind;
        Field = field;
        Details = details ?? _noDetails;
    }

    public string Code { get; }

    public ErrorKind Kind { get; }

    public string? Field { get; init; }

    public IReadOnlyDictionary<string, object> Details { get; }

    public bool Equals(Error? other) =>
        other is not null
        && Code == other.Code
        && Kind == other.Kind
        && Field == other.Field
        && Details.Count == other.Details.Count
        && Details.All(detail => other.Details.TryGetValue(detail.Key, out var value) && Equals(detail.Value, value));

    public override int GetHashCode() => HashCode.Combine(Code, Kind, Field, Details.Count);
}
