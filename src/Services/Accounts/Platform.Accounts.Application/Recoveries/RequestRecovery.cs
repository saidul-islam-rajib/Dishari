using FluentValidation;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Recoveries;
using Platform.Application;
using Platform.Contacts;
using Platform.Domain;

namespace Platform.Accounts.Application.Recoveries;

public sealed record RequestedRecovery(Guid RecoveryId, DateTimeOffset DecidableFrom, DateTimeOffset ExpiresAt);

public sealed record RequestRecovery(
    PhoneProof? Phone,
    Guid RequestId,
    string? Code,
    string? OldNumber,
    string? Name,
    string? Note) : ICommand<RequestedRecovery>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class RequestRecoveryValidator : AbstractValidator<RequestRecovery>
{
    public RequestRecoveryValidator() => RuleFor(request => request.Note)
        .MaximumLength(RecoveryClaim.MaximumNoteLength)
        .WithErrorCode(RequestErrorCodes.TooLong);
}

public interface IRecoveryStore
{
    Task<Recovery?> FindAsync(RecoveryId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Recovery>> ListOpenAsync(AccountId accountId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<Recovery>> ListOpenAsync(Guid? after, int size, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Recovery recovery);
}

public sealed class RequestRecoveryHandler(
    CodeCheck codes,
    IPhoneNumberReader numbers,
    IAccountStore accounts,
    IRecoveryStore recoveries,
    ISettings settings,
    IPersonalData personalData,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<RequestRecovery, RequestedRecovery>
{
    public async Task<Result<RequestedRecovery>> HandleAsync(RequestRecovery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var oldNumber = numbers.Read(request.OldNumber, values.List(AccountSettings.Countries));
        var name = PersonName.Create(request.Name);

        if (!oldNumber.Succeeded || !name.Succeeded)
        {
            return Result.Failure<RequestedRecovery>([.. oldNumber.Errors, .. name.Errors]);
        }

        var code = await codes.CheckAsync(request.Phone, request.RequestId, request.Code, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<RequestedRecovery>(code.Errors);
        }

        var now = clock.GetUtcNow();
        var claim = new RecoveryClaim(
            personalData.Protect(oldNumber.Value), code.Value.Contact, name.Value, request.Note?.Trim());
        var account = await accounts.FindByNumberAsync(claim.OldNumber.Index, cancellationToken);
        var recovery = Recovery.Request(
            new RecoveryId(identifiers.Next()),
            account?.Id,
            code.Value.PhoneId,
            claim,
            new RecoveryPeriod(
                TimeSpan.FromHours(values.WholeNumber(AccountSettings.RecoveryWaitHours)),
                TimeSpan.FromDays(values.WholeNumber(AccountSettings.RecoveryDays))),
            now);
        recoveries.Add(recovery);
        code.Value.Use(now);
        return new RequestedRecovery(recovery.Id.Value, recovery.DecidableFrom, recovery.ExpiresAt);
    }
}
