using Platform.Domain;

namespace Platform.Rides.Domain.Areas;

public readonly record struct KnownLicenceId(Guid Value) : IEntityId<KnownLicenceId>
{
    public static KnownLicenceId From(Guid value) => new(value);
}

public sealed class KnownLicence : AggregateRoot<KnownLicenceId>
{
    public KnownLicence(KnownLicenceId id, string service)
        : base(id) => Service = service;

    private KnownLicence()
    {
    }

    public string Service { get; private set; } = string.Empty;

    public bool IsOpen { get; private set; }

    public DateOnly? GoodUntil { get; private set; }

    public int Version { get; private set; }

    public void Learn(bool isOpen, DateOnly? goodUntil, int version)
    {
        if (version <= Version)
        {
            return;
        }

        IsOpen = isOpen;
        GoodUntil = goodUntil;
        Version = version;
    }

    public bool AllowsOn(DateOnly day) => IsOpen && (GoodUntil is null || day <= GoodUntil);
}
