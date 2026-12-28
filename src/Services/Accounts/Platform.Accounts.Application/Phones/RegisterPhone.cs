using Platform.Accounts.Domain.Phones;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Phones;

public sealed record RegisteredPhone(Guid PhoneId);

public sealed record RegisterPhone(string? InstallId, string? Secret, PhoneSystem System, string? AppVersion)
    : ICommand<RegisteredPhone>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public interface IPhoneStore
{
    Task<Phone?> FindAsync(PhoneId id, CancellationToken cancellationToken);

    Task<Phone?> FindAsync(InstallId installId, CancellationToken cancellationToken);

    void Add(Phone phone);
}

public sealed class RegisterPhoneHandler(IPhoneStore phones, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<RegisterPhone, RegisteredPhone>
{
    public async Task<Result<RegisteredPhone>> HandleAsync(RegisterPhone request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var installId = InstallId.Create(request.InstallId);
        var secret = PhoneSecret.Create(request.Secret);
        var appVersion = AppVersion.Create(request.AppVersion);
        Error[] errors = [.. installId.Errors, .. secret.Errors, .. appVersion.Errors];

        if (errors.Length > 0)
        {
            return Result.Failure<RegisteredPhone>(errors);
        }

        var now = clock.GetUtcNow();

        if (await phones.FindAsync(installId.Value, cancellationToken) is { } known)
        {
            var returned = known.Return(request.Secret, request.System, appVersion.Value, now);
            return returned.Succeeded
                ? new RegisteredPhone(known.Id.Value)
                : Result.Failure<RegisteredPhone>(returned.Errors);
        }

        var phone = Phone.Register(
            new PhoneId(identifiers.Next()), installId.Value, secret.Value, request.System, appVersion.Value, now);
        phones.Add(phone);
        return new RegisteredPhone(phone.Id.Value);
    }
}
