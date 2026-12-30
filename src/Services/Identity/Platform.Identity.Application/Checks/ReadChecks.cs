using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Domain.WorkPhotos;

namespace Platform.Identity.Application.Checks;

public sealed record CheckRow(
    Guid AccountId, string Name, string? Vehicle, string? City, RiderState? State, int Papers, DateTimeOffset Since)
    : IPersonRecord;

public sealed record PaperForTeam(
    Guid Id,
    string Kind,
    Guid? VehicleId,
    PaperState State,
    string? Number,
    DateOnly? LastDay,
    DateTimeOffset GivenAt,
    PaperRefusal? Refusal,
    IReadOnlyList<SidePicture> Pictures,
    int OthersWithNumber);

public sealed record VehicleForTeam(OwnVehicle Vehicle, int OthersWithPlate);

public sealed record RiderForTeam(
    string City,
    string? InvitedBy,
    RiderState State,
    string? Reason,
    DateTimeOffset OpenedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? LessonPassedAt,
    IReadOnlyList<VehicleForTeam> Vehicles,
    IReadOnlyList<PaperStep> Steps,
    DateOnly? GoodUntil,
    bool CanBeApproved,
    WorkForTeam? Work);

public sealed record WorkForTeam(WorkPhotoState State, DateOnly GoodUntil, string? OffReason);

public sealed record PersonForTeam(
    Guid AccountId, string Name, bool? IsWoman, RiderForTeam? Rider, IReadOnlyList<PaperForTeam> Papers) : IPersonRecord;

public sealed record PaperWords(IReadOnlyList<PaperKind> Papers, IReadOnlyList<RefusalReason> Refusals);

public sealed record ReadPaperWords : IQuery<PaperWords>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);
}

public sealed class ReadPaperWordsHandler(IPaperCatalog catalog) : IRequestHandler<ReadPaperWords, PaperWords>
{
    public Task<Result<PaperWords>> HandleAsync(ReadPaperWords request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new PaperWords(catalog.Papers, catalog.Refusals)));
}

public sealed record ListChecks : IQuery<IReadOnlyList<CheckRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);
}

public sealed class ListChecksHandler(ICheckStore checks, IPersonStore people, IPersonalData personalData, ISettings settings)
    : IRequestHandler<ListChecks, IReadOnlyList<CheckRow>>
{
    public async Task<Result<IReadOnlyList<CheckRow>>> HandleAsync(ListChecks request, CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(IdentitySettings.ChecksShown);
        var waiting = await checks.ListWaitingAsync(most, cancellationToken);
        Guid[] accounts = [.. waiting.Select(row => row.AccountId)];
        var names = await people.ListAsync(accounts, cancellationToken);
        var riders = (await checks.ListRidersAsync(accounts, cancellationToken)).ToDictionary(rider => rider.Id.Value);
        var vehicles = (await checks.ListVehiclesAsync(accounts, cancellationToken)).ToDictionary(vehicle => vehicle.Id);

        return Result.Success<IReadOnlyList<CheckRow>>(
        [
            .. from row in waiting
               let rider = riders.GetValueOrDefault(row.AccountId)
               let vehicle = rider?.VehicleInUse is { } id ? vehicles.GetValueOrDefault(id) : null
               select new CheckRow(
                   row.AccountId,
                   personalData.Reveal(names[row.AccountId].NameContent),
                   vehicle?.Kind,
                   rider?.City,
                   rider?.State,
                   row.Papers,
                   row.Since),
        ]);
    }
}

public sealed class CheckDesk(
    ICheckStore checks,
    IRiderStore riders,
    IPaperStore papers,
    IPersonStore people,
    ReadinessReader readiness,
    IWorkPhotoStore photos,
    IPersonalData personalData,
    ICurrentUser user)
{
    public Guid MemberId => user.AccountId!.Value;

    public async Task<Result<Person>> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (accountId == MemberId)
        {
            return new Error(PersonErrorCodes.IsSelf, ErrorKind.Forbidden);
        }

        await riders.LockAsync(accountId, cancellationToken);
        return await people.FindAsync(accountId, cancellationToken) is { } person
            ? person
            : new Error(PersonErrorCodes.Unknown, ErrorKind.NotFound, "accountId");
    }

    public async Task<PersonForTeam> ShowAsync(Person person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        var own = await papers.ListAsync(person.AccountId, cancellationToken);
        var shown = new List<PaperForTeam>(own.Count);

        foreach (var paper in own.Where(paper => paper.State is not (PaperState.Replaced or PaperState.Given)))
        {
            shown.Add(new PaperForTeam(
                paper.Id.Value,
                paper.Kind,
                paper.VehicleId?.Value,
                paper.State,
                paper.NumberContent is null ? null : personalData.Reveal(paper.NumberContent),
                paper.LastDay,
                paper.GivenAt,
                paper.Refusal,
                paper.Pictures,
                await checks.CountSameNumberAsync(paper, cancellationToken)));
        }

        return new PersonForTeam(
            person.AccountId,
            personalData.Reveal(person.NameContent),
            person.IsWoman,
            await riders.FindAsync(person.AccountId, cancellationToken) is { } rider
                ? await ShowAsync(rider, own, cancellationToken)
                : null,
            shown);
    }

    private async Task<RiderForTeam> ShowAsync(
        RiderProfile rider, IReadOnlyList<Paper> own, CancellationToken cancellationToken)
    {
        var vehicles = await riders.ListVehiclesAsync(rider.AccountId, cancellationToken);
        var ready = await readiness.ReadAsync(rider, vehicles, own, cancellationToken);
        var shown = new List<VehicleForTeam>(vehicles.Count);

        foreach (var vehicle in vehicles.OrderBy(vehicle => vehicle.AddedAt))
        {
            shown.Add(new VehicleForTeam(
                OwnVehicle.Of(vehicle, rider, personalData), await checks.CountSamePlateAsync(vehicle, cancellationToken)));
        }

        return new RiderForTeam(
            rider.City,
            rider.InvitedBy,
            rider.State,
            rider.Reason,
            rider.OpenedAt,
            rider.SentAt,
            rider.LessonPassedAt,
            shown,
            ready?.Steps ?? [],
            ready?.GoodUntil,
            rider.IsBeingChecked && ready?.AreAllGood == true,
            await photos.FindAsync(rider.AccountId, cancellationToken) is { } photo
                ? new WorkForTeam(photo.State, photo.GoodUntil, photo.OffReason)
                : null);
    }
}

public sealed record OpenPapers(Guid AccountId) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("papers.open", AccountId.ToString(), null) { NeedsReason = false };
}

public sealed class OpenPapersHandler(CheckDesk desk) : IRequestHandler<OpenPapers, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(OpenPapers request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.AccountId, cancellationToken);
        return found.Succeeded
            ? await desk.ShowAsync(found.Value, cancellationToken)
            : Result.Failure<PersonForTeam>(found.Errors);
    }
}

public sealed record OpenPaperPicture(Guid Id) : ICommand<PictureView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("papers.open_picture", Id.ToString(), null) { NeedsReason = false };
}

public sealed class OpenPaperPictureHandler(IPaperStore papers, IPersonalData personalData, ICurrentUser user)
    : IRequestHandler<OpenPaperPicture, PictureView>
{
    public async Task<Result<PictureView>> HandleAsync(OpenPaperPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await papers.FindPictureAsync(new PaperPictureId(request.Id), cancellationToken) switch
        {
            null or { IsFree: true } => new Error(PaperErrorCodes.UnknownPicture, ErrorKind.NotFound, "id"),
            var picture when picture.AccountId == user.AccountId => new Error(PersonErrorCodes.IsSelf, ErrorKind.Forbidden),
            var picture => new PictureView(picture.Format, personalData.RevealBytes(picture.Content)),
        };
    }
}
