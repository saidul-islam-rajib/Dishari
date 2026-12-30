using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Domain.WorkPhotos;

namespace Platform.Identity.Application.WorkPhotos;

public sealed record WorkPhotoRow(
    Guid AccountId,
    string Name,
    string? Vehicle,
    bool NeedsHelmet,
    Guid Picture,
    Guid? FacePicture,
    DateTimeOffset SentAt,
    DateOnly GoodUntil,
    string? Note,
    int RefusedInARow) : IPersonRecord;

public sealed record WorkPhotoList(IReadOnlyList<WorkPhotoRow> Waiting, IReadOnlyList<WorkPhotoRefusal> Refusals);

public sealed record ListWorkPhotos : IQuery<WorkPhotoList>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);
}

public sealed class ListWorkPhotosHandler(
    IWorkPhotoStore photos,
    ICheckStore checks,
    IPersonStore people,
    IPaperStore papers,
    IPaperCatalog catalog,
    IPersonalData personalData,
    ISettings settings)
    : IRequestHandler<ListWorkPhotos, WorkPhotoList>
{
    public async Task<Result<WorkPhotoList>> HandleAsync(ListWorkPhotos request, CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(IdentitySettings.ChecksShown);
        var waiting = await photos.ListWaitingAsync(most, cancellationToken);
        Guid[] accounts = [.. waiting.Select(photo => photo.AccountId)];
        var names = await people.ListAsync(accounts, cancellationToken);
        var riders = (await checks.ListRidersAsync(accounts, cancellationToken)).ToDictionary(rider => rider.Id.Value);
        var vehicles = (await checks.ListVehiclesAsync(accounts, cancellationToken)).ToDictionary(vehicle => vehicle.Id);
        var faces = await papers.ListAcceptedPicturesAsync(catalog.Face.Key, accounts, cancellationToken);

        return new WorkPhotoList(
            [
                .. from photo in waiting
                   let vehicle = riders[photo.AccountId].VehicleInUse is { } id ? vehicles.GetValueOrDefault(id)?.Kind : null
                   select new WorkPhotoRow(
                       photo.AccountId,
                       personalData.Reveal(names[photo.AccountId].NameContent),
                       vehicle,
                       catalog.NeedsHelmet(vehicle),
                       photo.PictureId!.Value.Value,
                       faces.TryGetValue(photo.AccountId, out var face) ? face : null,
                       photo.SentAt!.Value,
                       photo.GoodUntil,
                       photo.Note,
                       photo.RefusedInARow),
            ],
            catalog.WorkPhotoRefusals);
    }
}

public sealed class WorkPhotoDesk(CheckDesk desk, IWorkPhotoStore photos)
{
    public async Task<Result<Unit>> DecideAsync(
        Guid accountId, Guid picture, Action<WorkPhoto, Guid> decide, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decide);
        var person = await desk.FindAsync(accountId, cancellationToken);

        if (!person.Succeeded)
        {
            return Result.Failure<Unit>(person.Errors);
        }

        var id = new PaperPictureId(picture);

        if (await photos.FindAsync(accountId, cancellationToken) is not { State: WorkPhotoState.Waiting } photo || photo.PictureId != id)
        {
            return new Error(WorkPhotoErrorCodes.Decided, ErrorKind.Conflict);
        }

        decide(photo, desk.MemberId);
        await photos.RemovePictureAsync(id, cancellationToken);
        return Unit.Value;
    }
}

public sealed record AcceptWorkPhoto(Guid AccountId, Guid Picture) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("work_photos.accept", AccountId.ToString(), null) { NeedsReason = false };
}

public sealed class AcceptWorkPhotoHandler(WorkPhotoDesk desk, WorkPhotoBook book, TimeProvider clock)
    : IRequestHandler<AcceptWorkPhoto, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AcceptWorkPhoto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rules = await book.ReadRulesAsync(cancellationToken);
        return await desk.DecideAsync(
            request.AccountId,
            request.Picture,
            (photo, by) => photo.Accept(rules.NextDay, by, clock.GetUtcNow()),
            cancellationToken);
    }
}

public sealed record RefuseWorkPhoto(Guid AccountId, Guid Picture, string? Refusal, string? Note) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("work_photos.refuse", AccountId.ToString(), Refusal) { NeedsReason = false };
}

public sealed class RefuseWorkPhotoValidator : AbstractValidator<RefuseWorkPhoto>
{
    public RefuseWorkPhotoValidator(IPaperCatalog catalog)
    {
        RuleFor(request => request.Refusal)
            .Must(reason => catalog.WorkPhotoRefusals.Any(known => known.Key == reason))
            .WithErrorCode(WorkPhotoErrorCodes.UnknownRefusal);
        RuleFor(request => request.Note).Cascade(CascadeMode.Stop)
            .MaximumLength(SendWorkPhotoValidator.LongestNote).WithErrorCode(RequestErrorCodes.TooLong)
            .Must((request, note) => !string.IsNullOrWhiteSpace(note)
                || catalog.WorkPhotoRefusals.All(known => known.Key != request.Refusal || !known.NeedsNote))
            .WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class RefuseWorkPhotoHandler(WorkPhotoDesk desk, WorkPhotoBook book, IPaperCatalog catalog, TimeProvider clock)
    : IRequestHandler<RefuseWorkPhoto, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RefuseWorkPhoto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = catalog.WorkPhotoRefusals.Single(known => known.Key == request.Refusal);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var rules = await book.ReadRulesAsync(cancellationToken);
        return await desk.DecideAsync(
            request.AccountId,
            request.Picture,
            (photo, by) => photo.Refuse(
                reason.Key, note, reason.ClosesWork ? rules.Today.AddDays(-1) : photo.GoodUntil, by, clock.GetUtcNow()),
            cancellationToken);
    }
}

public sealed record SwitchWorkPhoto(Guid AccountId, bool IsOn, string? Reason) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideRiders);

    public AuditSubject Audit => new(IsOn ? "work_photos.on" : "work_photos.off", AccountId.ToString(), Reason);
}

public sealed class SwitchWorkPhotoHandler(CheckDesk desk, IRiderStore riders, IWorkPhotoStore photos, WorkPhotoBook book)
    : IRequestHandler<SwitchWorkPhoto, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(SwitchWorkPhoto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var person = await desk.FindAsync(request.AccountId, cancellationToken);

        if (!person.Succeeded)
        {
            return Result.Failure<PersonForTeam>(person.Errors);
        }

        if (await riders.FindAsync(request.AccountId, cancellationToken) is null)
        {
            return new Error(RiderErrorCodes.WrongState, ErrorKind.Conflict);
        }

        var rules = await book.ReadRulesAsync(cancellationToken);
        var photo = await photos.FindAsync(request.AccountId, cancellationToken);

        if (photo is null)
        {
            photo = new WorkPhoto(new WorkPhotoId(request.AccountId), rules.NextDay);
            photos.Add(photo);
        }

        if (request.IsOn)
        {
            if (photo.IsOff)
            {
                photo.SwitchOn(rules.NextDay);
            }
        }
        else
        {
            if (photo.PictureId is { } picture)
            {
                await photos.RemovePictureAsync(picture, cancellationToken);
            }

            photo.SwitchOff(request.Reason!.Trim());
        }

        return await desk.ShowAsync(person.Value, cancellationToken);
    }
}
