using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public static class PushAddressRules
{
    public const int Longest = 4096;
    public const string Language = @"\A[a-z]{2,3}\z";

    public static IRuleBuilderOptions<T, string?> HasPushAddress<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(Longest).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed record KeepPushPhone(PhoneSystem System, string? Address, string? Language) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class KeepPushPhoneValidator : AbstractValidator<KeepPushPhone>
{
    public KeepPushPhoneValidator()
    {
        RuleFor(request => request.Address).HasPushAddress();
        RuleFor(request => request.Language).NotEmpty().WithErrorCode(RequestErrorCodes.Required).Matches(PushAddressRules.Language).WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class KeepPushPhoneHandler(
    INoticeStore notices, IPhoneBook phones, IPersonalData personalData, IIdentifierSource identifiers, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<KeepPushPhone, Unit>
{
    public async Task<Result<Unit>> HandleAsync(KeepPushPhone request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (account, index) = (user.AccountId!.Value, personalData.Index(request.Address!));
        await notices.LockAsync(new Guid(index.AsSpan(0, 16)), cancellationToken);
        await notices.LockAsync(account, cancellationToken);
        var phone = await phones.FindAsync(index, cancellationToken);

        if (phone is null)
        {
            phone = new PushPhone(new PushPhoneId(identifiers.Next()), index);
            phones.Add(phone);
        }

        phone.Belong(account, request.System, personalData.Protect(request.Address!), request.Language!, clock.GetUtcNow());
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.MostPhones);

        foreach (var old in (await phones.ListAsync(account, cancellationToken))
            .Where(known => known.Id != phone.Id).OrderByDescending(known => known.SeenAt).Skip(most - 1))
        {
            phones.Remove(old);
        }

        return Unit.Value;
    }
}

public sealed record ForgetPushPhone(string? Address) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ForgetPushPhoneValidator : AbstractValidator<ForgetPushPhone>
{
    public ForgetPushPhoneValidator() => RuleFor(request => request.Address).HasPushAddress();
}

public sealed class ForgetPushPhoneHandler(IPhoneBook phones, IPersonalData personalData, ICurrentUser user) : IRequestHandler<ForgetPushPhone, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ForgetPushPhone request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await phones.FindAsync(personalData.Index(request.Address!), cancellationToken) is { } phone && phone.AccountId == user.AccountId)
        {
            phones.Remove(phone);
        }

        return Unit.Value;
    }
}

public sealed record ShowOnLockScreen(Guid RideId, PhoneSystem System, string? Address) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ShowOnLockScreenValidator : AbstractValidator<ShowOnLockScreen>
{
    public ShowOnLockScreenValidator() => RuleFor(request => request.Address).HasPushAddress();
}

public sealed class ShowOnLockScreenHandler(
    INoticeStore notices, IPhoneBook phones, InboxReader inbox, IPersonalData personalData, IIdentifierSource identifiers, ICurrentUser user)
    : IRequestHandler<ShowOnLockScreen, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ShowOnLockScreen request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        await notices.LockAsync(account, cancellationToken);

        if (await inbox.ReadChoicesAsync(account, cancellationToken) is not { IsLockScreenOn: true, WantsLockScreen: true })
        {
            return new Error(NoticeErrorCodes.LockScreenOff, ErrorKind.Conflict);
        }

        if (!await notices.IsRideRunningAsync(request.RideId, account, cancellationToken))
        {
            return new Error(NoticeErrorCodes.NoRide, ErrorKind.NotFound, "rideId");
        }

        var screen = await phones.FindScreenAsync(request.RideId, account, cancellationToken);

        if (screen is null)
        {
            screen = new LockScreen(new LockScreenId(identifiers.Next()), request.RideId, account, LockScreenStep.Coming);
            phones.Add(screen);
        }

        screen.Belong(request.System, personalData.Protect(request.Address!));
        return Unit.Value;
    }
}

public sealed record HideFromLockScreen(Guid RideId) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class HideFromLockScreenHandler(IPhoneBook phones, ICurrentUser user) : IRequestHandler<HideFromLockScreen, Unit>
{
    public async Task<Result<Unit>> HandleAsync(HideFromLockScreen request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await phones.FindScreenAsync(request.RideId, user.AccountId!.Value, cancellationToken) is { } screen)
        {
            screen.Hide();
        }

        return Unit.Value;
    }
}
