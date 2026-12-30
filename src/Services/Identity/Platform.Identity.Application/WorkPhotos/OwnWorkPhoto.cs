using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.WorkPhotos;

namespace Platform.Identity.Application.WorkPhotos;

public sealed record OwnWorkPhoto(
    WorkPhotoState State,
    DateOnly GoodUntil,
    DateOnly SendFrom,
    bool IsClosed,
    bool NeedsHelmet,
    bool HasAgreed,
    string? Refusal,
    string? RefusalNote);

public sealed record OwnWorkPhotoAnswer(OwnWorkPhoto? Photo);

public sealed class OwnWorkPhotoRoom(
    IRiderStore riders, WorkPhotoBook book, IPaperCatalog catalog, ICurrentUser user)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<OwnWorkPhotoAnswer> ShowAsync(CancellationToken cancellationToken)
    {
        if (await riders.FindAsync(AccountId, cancellationToken) is not { State: RiderState.Approved } rider
            || await book.FindNeededAsync(AccountId, cancellationToken) is not { } photo)
        {
            return new OwnWorkPhotoAnswer(null);
        }

        var rules = await book.ReadRulesAsync(cancellationToken);
        var from = photo.CanSendFrom(rules.EarlyDays);
        var vehicles = await riders.ListVehiclesAsync(AccountId, cancellationToken);
        return new OwnWorkPhotoAnswer(new OwnWorkPhoto(
            photo.State,
            photo.GoodUntil,
            from < rules.Today ? rules.Today : from,
            photo.GoodUntil < rules.Today,
            catalog.NeedsHelmet(vehicles.SingleOrDefault(vehicle => vehicle.Id == rider.VehicleInUse)?.Kind),
            photo.AgreedAt is not null,
            photo.Refusal,
            photo.RefusalNote));
    }
}

public sealed record ReadOwnWorkPhoto : IQuery<OwnWorkPhotoAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnWorkPhotoHandler(OwnWorkPhotoRoom room) : IRequestHandler<ReadOwnWorkPhoto, OwnWorkPhotoAnswer>
{
    public async Task<Result<OwnWorkPhotoAnswer>> HandleAsync(ReadOwnWorkPhoto request, CancellationToken cancellationToken) =>
        await room.ShowAsync(cancellationToken);
}

public sealed record SendWorkPhoto(Guid Picture, bool Agrees, string? Note) : ICommand<OwnWorkPhotoAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SendWorkPhotoValidator : AbstractValidator<SendWorkPhoto>
{
    public const int LongestNote = 300;

    public SendWorkPhotoValidator() =>
        RuleFor(request => request.Note).MaximumLength(LongestNote).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class SendWorkPhotoHandler(
    IRiderStore riders, IPaperStore papers, WorkPhotoBook book, OwnWorkPhotoRoom room, TimeProvider clock)
    : IRequestHandler<SendWorkPhoto, OwnWorkPhotoAnswer>
{
    public async Task<Result<OwnWorkPhotoAnswer>> HandleAsync(SendWorkPhoto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await riders.LockAsync(room.AccountId, cancellationToken);

        if (await riders.FindAsync(room.AccountId, cancellationToken) is not { State: RiderState.Approved }
            || await book.FindNeededAsync(room.AccountId, cancellationToken) is not { } photo)
        {
            return new Error(WorkPhotoErrorCodes.NotNeeded, ErrorKind.Conflict);
        }

        var id = new PaperPictureId(request.Picture);

        if (photo.PictureId == id)
        {
            return await room.ShowAsync(cancellationToken);
        }

        if (await papers.FindPictureAsync(id, cancellationToken) is not { IsFree: true } picture
            || picture.AccountId != room.AccountId)
        {
            return new Error(PaperErrorCodes.UnknownPicture, ErrorKind.NotFound, "picture");
        }

        var rules = await book.ReadRulesAsync(cancellationToken);
        var note = PlainText.Clean(request.Note);
        var sent = photo.Send(
            id,
            note.Length == 0 ? null : note,
            request.Agrees,
            photo.CanSendFrom(rules.EarlyDays) <= rules.Today,
            clock.GetUtcNow());

        if (!sent.Succeeded)
        {
            return Result.Failure<OwnWorkPhotoAnswer>(sent.Errors);
        }

        picture.UseForWork();
        return await room.ShowAsync(cancellationToken);
    }
}
