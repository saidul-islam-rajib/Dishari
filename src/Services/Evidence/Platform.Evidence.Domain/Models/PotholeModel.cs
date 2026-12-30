using Platform.Domain;

namespace Platform.Evidence.Domain.Models;

public readonly record struct PotholeModelId(Guid Value) : IEntityId<PotholeModelId>
{
    public static PotholeModelId From(Guid value) => new(value);
}

public sealed class PotholeModel : AggregateRoot<PotholeModelId>
{
    public PotholeModel(PotholeModelId id, int number, ModelFacts facts, Guid broughtBy, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(facts);
        Number = number;
        Facts = facts;
        Fingerprint = facts.Network.Sha256;
        BroughtBy = broughtBy;
        BroughtAt = now;
    }

    private PotholeModel()
    {
    }

    public int Number { get; private set; }

    public ModelFacts Facts { get; private set; } = null!;

    public string Fingerprint { get; private set; } = null!;

    public Guid BroughtBy { get; private set; }

    public DateTimeOffset BroughtAt { get; private set; }

    public string FileKey => Id.Value.ToString();
}

public static class ModelErrorCodes
{
    public const string Unreadable = "models.unreadable";
    public const string Damaged = "models.damaged";
    public const string TooLarge = "models.too_large";
    public const string UnknownNames = "models.unknown_names";
    public const string Same = "models.same";
    public const string Unknown = "models.unknown";
    public const string AlreadyLive = "models.already_live";
    public const string NoneLive = "models.none_live";
    public const string NothingBefore = "models.nothing_before";
    public const string ChangedMeanwhile = "models.changed_meanwhile";
    public const string NotScored = "models.not_scored";
    public const string NotCompared = "models.not_compared";
    public const string MissesMore = "models.misses_more";
    public const string LowerScore = "models.lower_score";
    public const string MoreFalse = "models.more_false";
    public const string WorseCondition = "models.worse_condition";
}
