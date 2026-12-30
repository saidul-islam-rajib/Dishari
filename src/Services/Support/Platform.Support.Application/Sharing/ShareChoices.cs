using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Sharing;

namespace Platform.Support.Application.Sharing;

public interface IShareChoiceStore
{
    Task<ShareChoice?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<ShareMessage?> FindMessageAsync(ShareMessageId id, CancellationToken cancellationToken);

    Task<bool> HasMessagesAsync(Guid tripId, CancellationToken cancellationToken);

    void Add(ShareChoice choice);

    void Add(ShareMessage message);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record ShareChoiceView(bool WasAsked, bool IsOn, bool EveryRide, int FromHour, int ToHour, IReadOnlyList<Guid> ContactIds);

public sealed record ReadShareChoice : IQuery<ShareChoiceView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadShareChoiceHandler(IShareChoiceStore choices, ISettings settings, ICurrentUser user)
    : IRequestHandler<ReadShareChoice, ShareChoiceView>
{
    public async Task<Result<ShareChoiceView>> HandleAsync(ReadShareChoice request, CancellationToken cancellationToken)
    {
        if (await choices.FindAsync(user.AccountId!.Value, cancellationToken) is { Wish: var wish })
        {
            return Write(wish);
        }

        var values = await settings.ReadAsync(cancellationToken);
        return new ShareChoiceView(
            false, false, false, values.WholeNumber(SupportSettings.ShareFromHour), values.WholeNumber(SupportSettings.ShareToHour), []);
    }

    internal static ShareChoiceView Write(ShareWish wish) =>
        new(true, wish.IsOn, wish.EveryRide, wish.Hours.From, wish.Hours.To, wish.ContactIds);
}

public sealed record ChooseSharing(bool IsOn, bool EveryRide, int FromHour, int ToHour, IReadOnlyList<Guid>? ContactIds, string? Language)
    : ICommand<ShareChoiceView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ChooseSharingValidator : AbstractValidator<ChooseSharing>
{
    public ChooseSharingValidator()
    {
        RuleFor(request => request.FromHour).InclusiveBetween(0, ShareHours.HoursADay - 1).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.ToHour).InclusiveBetween(0, ShareHours.HoursADay - 1).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.ContactIds).NotEmpty().When(request => request.IsOn).WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Language).HasLanguageForm();
    }
}

public sealed class ChooseSharingHandler(
    IShareChoiceStore choices, IContactStore contacts, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ChooseSharing, ShareChoiceView>
{
    public async Task<Result<ShareChoiceView>> HandleAsync(ChooseSharing request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var chosen = (request.ContactIds ?? []).Distinct().ToList();
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.MostShareContacts);

        if (chosen.Count > most)
        {
            return new Error(
                ShareChoiceErrorCodes.TooMany, ErrorKind.Invalid, "contactIds", new Dictionary<string, object> { ["most"] = most });
        }

        var agreed = (await contacts.ListAsync(account, cancellationToken))
            .Where(contact => contact.State == ContactState.Agreed)
            .Select(contact => contact.Id.Value);

        if (chosen.Except(agreed).Any())
        {
            return new Error(ShareChoiceErrorCodes.NotAgreed, ErrorKind.Invalid, "contactIds");
        }

        var wish = new ShareWish(request.IsOn, request.EveryRide, new ShareHours(request.FromHour, request.ToHour), chosen, request.Language!);
        await contacts.LockAsync(account, cancellationToken);

        if (await choices.FindAsync(account, cancellationToken) is { } known)
        {
            known.Change(wish, clock.GetUtcNow());
        }
        else
        {
            choices.Add(new ShareChoice(new ShareChoiceId(account), wish, clock.GetUtcNow()));
        }

        return ReadShareChoiceHandler.Write(wish);
    }
}

public static class ShareChoiceErrorCodes
{
    public const string TooMany = "ride_sharing.too_many";
    public const string NotAgreed = "ride_sharing.not_agreed";
}
