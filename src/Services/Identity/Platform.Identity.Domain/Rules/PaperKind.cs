namespace Platform.Identity.Domain.Rules;

public enum PaperOwner
{
    Person,
    Vehicle,
}

public enum PaperSide
{
    Front,
    Back,
}

public enum PaperCase
{
    Always,
    NotOwn,
}

public sealed record PaperText(string Name, string Help);

public sealed record PaperKind
{
    public required string Key { get; init; }

    public required PaperOwner Of { get; init; }

    public required IReadOnlyList<PaperSide> Pictures { get; init; }

    public string? Number { get; init; }

    public bool HasLastDay { get; init; }

    public bool OneAccount { get; init; }

    public PaperCase Only { get; init; }

    public required IReadOnlyDictionary<string, PaperText> Texts { get; init; }
}
