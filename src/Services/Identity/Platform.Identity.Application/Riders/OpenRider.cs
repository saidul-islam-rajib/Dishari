using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record SaveRider(string? City, string? Name, string? InvitedBy) : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SaveRiderValidator : AbstractValidator<SaveRider>
{
    public const int LongestCode = 20;

    public SaveRiderValidator()
    {
        RuleFor(request => request.City).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).HasPersonName();
        RuleFor(request => request.InvitedBy).Cascade(CascadeMode.Stop)
            .MaximumLength(LongestCode).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(code => string.IsNullOrWhiteSpace(code) || code.Trim().All(char.IsLetterOrDigit))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class SaveRiderHandler(
    IRiderStore riders, OwnRiderRoom room, PersonBook people, ISettings settings, ICurrentUser user, TimeProvider clock)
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

        var code = string.IsNullOrWhiteSpace(request.InvitedBy) ? null : request.InvitedBy.Trim().ToUpperInvariant();
        var changed = known?.Change(request.City!, code) ?? Result.Success();

        if (!changed.Succeeded)
        {
            return Result.Failure<OwnRider>(changed.Errors);
        }

        var named = await people.NameAsync(room.AccountId, request.Name, cancellationToken);

        if (!named.Succeeded)
        {
            return Result.Failure<OwnRider>(named.Errors);
        }

        if (known is null)
        {
            known = new RiderProfile(new RiderProfileId(room.AccountId), request.City!, code, clock.GetUtcNow());
            riders.Add(known);
        }

        return await room.ShowAsync(known, cancellationToken);
    }
}

public sealed record SendRider : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SendRiderHandler(
    IRiderStore riders, IPaperStore papers, OwnRiderRoom room, ReadinessReader readiness, TimeProvider clock)
    : IRequestHandler<SendRider, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(SendRider request, CancellationToken cancellationToken)
    {
        var found = await room.FindAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnRider>(found.Errors);
        }

        var vehicles = await riders.ListVehiclesAsync(room.AccountId, cancellationToken);
        var own = await papers.ListAsync(room.AccountId, cancellationToken);
        var ready = await readiness.ReadAsync(found.Value, vehicles, own, cancellationToken);
        var sent = found.Value.Send(ready?.AreAllGiven == true, clock.GetUtcNow());

        if (!sent.Succeeded)
        {
            return Result.Failure<OwnRider>(sent.Errors);
        }

        foreach (var paper in own)
        {
            paper.Send();
        }

        return await room.ShowAsync(found.Value, vehicles, own, cancellationToken);
    }
}
