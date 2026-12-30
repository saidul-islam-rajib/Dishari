using Platform.Domain;

namespace Platform.Identity.Domain.Licences;

public readonly record struct CompanyServiceId(Guid Value) : IEntityId<CompanyServiceId>
{
    public static CompanyServiceId From(Guid value) => new(value);
}

public static class LicenceErrorCodes
{
    public const string UnknownService = "services.unknown";
    public const string LicenceNeeded = "services.licence_needed";
}

public sealed record Licence(string Number, string GivenBy, DateOnly FirstDay, DateOnly LastDay)
{
    public static Licence None { get; } = new(string.Empty, string.Empty, DateOnly.MinValue, DateOnly.MinValue);

    public bool IsGood(DateOnly today) => FirstDay <= today && today <= LastDay;
}

public sealed class CompanyService : AggregateRoot<CompanyServiceId>
{
    public CompanyService(CompanyServiceId id, string service)
        : base(id) => Service = service;

    private CompanyService()
    {
    }

    public string Service { get; private set; } = string.Empty;

    public Licence Licence { get; private set; } = Licence.None;

    public DateOnly LastDay { get; private set; }

    public bool IsOn { get; private set; }

    public int Version { get; private set; }

    public bool HasLicence => Licence != Licence.None;

    public Result Change(Licence? licence, bool isOn, DateOnly today)
    {
        if (isOn && licence?.IsGood(today) != true)
        {
            return new Error(LicenceErrorCodes.LicenceNeeded, ErrorKind.Conflict);
        }

        Licence = licence ?? Licence.None;
        LastDay = Licence.LastDay;
        IsOn = isOn;
        Version++;
        return Result.Success();
    }

    public bool IsOpen(DateOnly today) => IsOn && Licence.IsGood(today);

    public void Close()
    {
        IsOn = false;
        Version++;
    }
}
