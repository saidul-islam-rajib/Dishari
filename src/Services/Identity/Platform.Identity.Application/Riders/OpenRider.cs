using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record SaveRider(string? City, string? Name, string? InvitedBy) : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SaveRiderValidator : AbstractValidator<SaveRider>
{
    public const int LongestName = 120;
    public const int LongestCode = 20;

    public SaveRiderValidator()
    {
        RuleFor(request => request.City).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(name => name!.Any(char.IsLetter)).WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.InvitedBy).Cascade(CascadeMode.Stop)
            .MaximumLength(LongestCode).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(code => string.IsNullOrWhiteSpace(code) || code.Trim().All(char.IsLetterOrDigit))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class SaveRiderHandler(
    IRiderStore riders, OwnRiderRoom room, ISettings settings, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SaveRider, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(SaveRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (user.PhoneNumber is null)
        {
            return new Error(RiderErrorCodes.NumberNeeded, ErrorKind.Conflict);
        }

        await riders.LockAsync(room.AccountId, cancellationToken);
        var known = await riders.FindAsync(room.AccountId, cancellationToken);
        var cities = (await settings.ReadAsync(cancellationToken)).List(IdentitySettings.Cities);

        if (!cities.Contains(request.City) && known?.City != request.City)
        {
            return new Error(RiderErrorCodes.UnknownCity, ErrorKind.Invalid, "city");
        }

        var name = PlainText.Clean(request.Name);
        var code = string.IsNullOrWhiteSpace(request.InvitedBy) ? null : request.InvitedBy.Trim().ToUpperInvariant();
        var details = new RiderDetails(request.City!, personalData.Protect(name), code);

        if (known is null)
        {
            var profile = new RiderProfile(new RiderProfileId(room.AccountId), details, clock.GetUtcNow());
            riders.Add(profile);
            return await room.ShowAsync(profile, [], cancellationToken);
        }

        var changed = known.Change(details, personalData.Reveal(known.NameContent) == name);
        return changed.Succeeded ? await room.ShowAsync(known, cancellationToken) : Result.Failure<OwnRider>(changed.Errors);
    }
}
