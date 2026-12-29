using Platform.Domain;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Domain.Senders;

public sealed class Sender(Guid accountId)
{
    public Guid AccountId { get; private set; } = accountId;

    public DateTimeOffset? AdultAt { get; private set; }

    public bool HasGuardian { get; private set; }

    public bool LacksNumber { get; private set; }

    public int Version { get; private set; }

    public DateTimeOffset? LeftAt { get; private set; }

    public bool Trusted { get; private set; }

    public Result<Unit> Trust(bool trusted)
    {
        if (LeftAt is not null)
        {
            return new Error(SenderErrorCodes.Unknown, ErrorKind.NotFound, "accountId");
        }

        Trusted = trusted;
        return Unit.Value;
    }

    public void Learn(DateTimeOffset? adultAt, bool hasGuardian, bool hasNumber, int version)
    {
        if (LeftAt is not null || version <= Version)
        {
            return;
        }

        AdultAt = adultAt;
        HasGuardian = hasGuardian;
        LacksNumber = !hasNumber;
        Version = version;
    }

    public void Leave(DateTimeOffset now)
    {
        LeftAt ??= now;
        AdultAt = null;
        HasGuardian = false;
        LacksNumber = false;
        Trusted = false;
        Version = 0;
    }

    public Result<Unit> Check(DateTimeOffset now) => this switch
    {
        { Version: 0 } => new Error(UploadErrorCodes.AgeNeeded, ErrorKind.Forbidden),
        { LacksNumber: true } => new Error(UploadErrorCodes.NumberNeeded, ErrorKind.Forbidden),
        { HasGuardian: false } when AdultAt > now => new Error(UploadErrorCodes.GuardianNeeded, ErrorKind.Forbidden),
        _ => Unit.Value,
    };
}

public static class SenderErrorCodes
{
    public const string Unknown = "senders.unknown";
}
