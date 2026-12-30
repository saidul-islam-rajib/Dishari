using System.Security.Cryptography;
using FluentValidation;
using Platform.Application;
using Platform.Contacts;
using Platform.Domain;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Application.Contacts;

public sealed record ContactView(
    Guid Id, string Name, string Number, ContactState State, DateTimeOffset AskedAt, bool HasOpenCode)
{
    internal static ContactView Of(EmergencyContact contact, IPersonalData personalData, DateTimeOffset now) => new(
        contact.Id.Value,
        contact.Name,
        personalData.Reveal(contact.NumberContent),
        contact.State,
        contact.AskedAt,
        contact.HasOpenCode(now));
}

public sealed record ListContacts : IQuery<IReadOnlyList<ContactView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListContactsHandler(IContactStore contacts, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ListContacts, IReadOnlyList<ContactView>>
{
    public async Task<Result<IReadOnlyList<ContactView>>> HandleAsync(ListContacts request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var own = await contacts.ListAsync(user.AccountId!.Value, cancellationToken);
        return Result.Success<IReadOnlyList<ContactView>>([.. own.Select(contact => ContactView.Of(contact, personalData, now))]);
    }
}

public sealed record AskContact(Guid Id, string? Name, string? Number, string? Language) : ICommand<ContactView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskContactValidator : AbstractValidator<AskContact>
{
    public const int LongestName = 60;

    public AskContactValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Number).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Language).HasLanguageForm();
    }
}

public sealed record AskContactAgain(Guid Id, string? Language) : ICommand<ContactView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskContactAgainValidator : AbstractValidator<AskContactAgain>
{
    public AskContactAgainValidator() => RuleFor(request => request.Language).HasLanguageForm();
}

internal static class LanguageRule
{
    private const string Pattern = @"\A[a-z]{2,3}\z";

    public static IRuleBuilderOptions<T, string?> HasLanguageForm<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Matches(Pattern).WithErrorCode(RequestErrorCodes.WrongFormat);
}

public sealed class ContactAsking(
    IContactStore contacts,
    ISettings settings,
    IPersonalData personalData,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<Unit>> AskAsync(EmergencyContact contact, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contact);

        if (user.PhoneNumber is not { Length: > 0 } ownNumber)
        {
            return new Error(ContactErrorCodes.NumberNeeded, ErrorKind.Conflict);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var quiet = now - TimeSpan.FromDays(values.WholeNumber(SupportSettings.ContactQuietDays));
        await contacts.ForgetAsksAsync(quiet < now - _counted ? quiet : now - _counted, cancellationToken);
        var counts = await contacts.CountAsksAsync(
            contact.AccountId, contact.NumberIndex, now - _counted, quiet, cancellationToken);

        if (counts.WasStopped)
        {
            return new Error(ContactErrorCodes.StoppedBefore, ErrorKind.Conflict, "number");
        }

        if (Math.Max(counts.ByAccount, counts.ToNumber) >= values.WholeNumber(SupportSettings.ContactAsksADay))
        {
            return new Error(ContactErrorCodes.AskedTooOften, ErrorKind.Limited);
        }

        contact.Ask(
            personalData.Protect(CodeNumbers.Create(values.WholeNumber(SupportSettings.ContactCodeDigits))),
            personalData.Protect(ownNumber),
            language,
            new CodeLimits(
                TimeSpan.FromMinutes(values.WholeNumber(SupportSettings.ContactCodeMinutes)),
                values.WholeNumber(SupportSettings.ContactCodeTries)),
            identifiers.Next(),
            now);
        contacts.Add(new ContactAsk(new ContactAskId(identifiers.Next()), contact.AccountId, contact.NumberIndex, now));
        return Unit.Value;
    }
}

public sealed class AskContactHandler(
    IContactStore contacts,
    ContactAsking asking,
    IPhoneNumberReader numbers,
    ISettings settings,
    IPersonalData personalData,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<AskContact, ContactView>
{
    private const int KeyBytes = 24;

    public async Task<Result<ContactView>> HandleAsync(AskContact request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var number = numbers.Read(request.Number, values.List(SupportSettings.ContactCountries));

        if (!number.Succeeded)
        {
            return Result.Failure<ContactView>(number.Errors);
        }

        if (number.Value.Value == user.PhoneNumber)
        {
            return new Error(ContactErrorCodes.OwnNumber, ErrorKind.Invalid, "number");
        }

        var account = user.AccountId!.Value;
        await contacts.LockAsync(account, cancellationToken);
        var own = await contacts.ListAsync(account, cancellationToken);
        var index = personalData.Index(number.Value.Value);

        if (own.FirstOrDefault(contact => contact.NumberIndex.AsSpan().SequenceEqual(index)) is { } known)
        {
            return known.Id.Value == request.Id
                ? ContactView.Of(known, personalData, clock.GetUtcNow())
                : new Error(ContactErrorCodes.Known, ErrorKind.Conflict, "number");
        }

        if (await contacts.FindAsync(new EmergencyContactId(request.Id), cancellationToken) is not null)
        {
            return new Error(ContactErrorCodes.Known, ErrorKind.Conflict, "id");
        }

        var most = values.WholeNumber(SupportSettings.MostContacts);

        if (own.Count >= most)
        {
            return new Error(
                ContactErrorCodes.TooMany, ErrorKind.Conflict, details: new Dictionary<string, object> { ["most"] = most });
        }

        var key = RandomNumberGenerator.GetHexString(KeyBytes * 2, lowercase: true);
        var contact = new EmergencyContact(
            new EmergencyContactId(request.Id),
            account,
            request.Name!.Trim(),
            new HiddenNumber(personalData.Protect(number.Value.Value), index),
            new HiddenKey(personalData.Protect(key), personalData.Index(key)));
        var asked = await asking.AskAsync(contact, request.Language!, cancellationToken);

        if (!asked.Succeeded)
        {
            return Result.Failure<ContactView>(asked.Errors);
        }

        contacts.Add(contact);
        return ContactView.Of(contact, personalData, clock.GetUtcNow());
    }
}

public sealed class AskContactAgainHandler(
    IContactStore contacts, ContactAsking asking, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AskContactAgain, ContactView>
{
    public async Task<Result<ContactView>> HandleAsync(AskContactAgain request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await contacts.LockAsync(user.AccountId!.Value, cancellationToken);
        var found = await contacts.FindOwnAsync(request.Id, user, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<ContactView>(found.Errors);
        }

        if (found.Value.State != ContactState.Waiting)
        {
            return new Error(ContactErrorCodes.NotWaiting, ErrorKind.Conflict);
        }

        var asked = await asking.AskAsync(found.Value, request.Language!, cancellationToken);
        return asked.Succeeded
            ? ContactView.Of(found.Value, personalData, clock.GetUtcNow())
            : Result.Failure<ContactView>(asked.Errors);
    }
}
