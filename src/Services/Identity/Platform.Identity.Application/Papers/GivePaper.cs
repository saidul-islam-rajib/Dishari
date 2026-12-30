using System.Text.RegularExpressions;
using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Papers;

public sealed record GivePaper : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;

    public Guid Id { get; init; }

    public string? Kind { get; init; }

    public Guid? VehicleId { get; init; }

    public string? Number { get; init; }

    public DateOnly? LastDay { get; init; }

    public IReadOnlyList<SidePicture?>? Pictures { get; init; }
}

public sealed class GivePaperValidator : AbstractValidator<GivePaper>
{
    public GivePaperValidator(IPaperCatalog catalog)
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).Must(kind => catalog.Find(kind) is not null).WithErrorCode(RuleErrorCodes.UnknownPaper);
        RuleFor(request => request.Pictures).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed record PaperKeeper(Guid AccountId, bool IsBeingChecked, bool IsWaiting);

public sealed class PaperTaker(IPaperStore papers, IPersonalData personalData, LocalCalendar calendar, TimeProvider clock)
{
    public const int MostYears = 50;

    private static readonly TimeSpan _patternLimit = TimeSpan.FromSeconds(1);

    public async Task<Result<Paper>> ReplaceAsync(
        GivePaper request,
        PaperKind kind,
        VehicleId? vehicle,
        PaperKeeper keeper,
        IReadOnlyCollection<Paper> known,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(keeper);

        if (known.SingleOrDefault(paper => paper.Id.Value == request.Id) is { } same)
        {
            return same;
        }

        if (await papers.FindAsync(new PaperId(request.Id), cancellationToken) is not null)
        {
            return new Error(PaperErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var older = known.Where(paper => paper.IsOf(kind.Key, vehicle)).ToArray();

        if (keeper.IsBeingChecked && older.Any(paper => paper.State == PaperState.Waiting))
        {
            return new Error(RiderErrorCodes.BeingChecked, ErrorKind.Conflict);
        }

        var taken = await TakeAsync(request, kind, vehicle, keeper, cancellationToken);

        if (taken.Succeeded)
        {
            foreach (var old in older.Where(paper => paper.IsPending || paper.State == PaperState.Refused))
            {
                old.Replace(clock.GetUtcNow());
            }
        }

        return taken;
    }

    private async Task<Result<Paper>> TakeAsync(
        GivePaper request, PaperKind kind, VehicleId? vehicle, PaperKeeper keeper, CancellationToken cancellationToken)
    {
        var number = PlainText.UsePlainDigits(PlainText.Clean(request.Number));

        if (CheckWords(request, kind, number) is { } wrong)
        {
            return wrong;
        }

        var index = kind.Number is null ? null : personalData.Index($"{kind.Key}:{PlainText.Compare(number)}");

        if (kind.OneAccount && await papers.IsAcceptedElsewhereAsync(kind.Key, index!, keeper.AccountId, cancellationToken))
        {
            return new Error(PaperErrorCodes.UsedElsewhere, ErrorKind.Conflict, "number");
        }

        var id = new PaperId(request.Id);
        var pictures = await FindPicturesAsync(request, kind, keeper.AccountId, cancellationToken);

        if (!pictures.Succeeded)
        {
            return Result.Failure<Paper>(pictures.Errors);
        }

        foreach (var picture in pictures.Value)
        {
            picture.Join(id);
        }

        var details = new PaperDetails
        {
            Kind = kind.Key,
            VehicleId = vehicle,
            NumberContent = kind.Number is null ? null : personalData.Protect(number),
            NumberIndex = index,
            LastDay = kind.HasLastDay ? request.LastDay : null,
            Pictures = [.. request.Pictures!.Select(picture => picture!)],
        };
        var paper = new Paper(id, keeper.AccountId, details, keeper.IsWaiting, clock.GetUtcNow());
        papers.Add(paper);
        return paper;
    }

    private Error? CheckWords(GivePaper request, PaperKind kind, string number)
    {
        if (kind.Number is not null && number.Length == 0)
        {
            return new Error(PaperErrorCodes.NumberNeeded, ErrorKind.Invalid, "number");
        }

        if (kind.Number is not null && !Regex.IsMatch(number, kind.Number, RegexOptions.CultureInvariant, _patternLimit))
        {
            return new Error(PaperErrorCodes.WrongNumber, ErrorKind.Invalid, "number");
        }

        if (kind.HasLastDay)
        {
            var today = clock.GetDate(calendar.Zone);
            return request.LastDay switch
            {
                null => new Error(PaperErrorCodes.LastDayNeeded, ErrorKind.Invalid, "lastDay"),
                { } last when last < today => new Error(PaperErrorCodes.Ended, ErrorKind.Invalid, "lastDay"),
                { } last when last > today.AddYears(MostYears) => new Error(RequestErrorCodes.OutOfRange, ErrorKind.Invalid, "lastDay"),
                _ => CheckSides(request, kind),
            };
        }

        return CheckSides(request, kind);
    }

    private static Error? CheckSides(GivePaper request, PaperKind kind) =>
        request.Pictures!.All(picture => picture is not null)
        && request.Pictures!.Select(picture => picture!.Side).Order().SequenceEqual(kind.Pictures.Order())
        && request.Pictures!.Select(picture => picture!.Picture).Distinct().Count() == kind.Pictures.Count
            ? null
            : new Error(PaperErrorCodes.WrongPictures, ErrorKind.Invalid, "pictures");

    private async Task<Result<IReadOnlyList<PaperPicture>>> FindPicturesAsync(
        GivePaper request, PaperKind kind, Guid accountId, CancellationToken cancellationToken)
    {
        var found = new List<PaperPicture>(kind.Pictures.Count);

        foreach (var side in request.Pictures!)
        {
            if (await papers.FindPictureAsync(new PaperPictureId(side!.Picture), cancellationToken) is not { PaperId: null } picture
                || picture.AccountId != accountId)
            {
                return new Error(PaperErrorCodes.UnknownPicture, ErrorKind.NotFound, "pictures");
            }

            found.Add(picture);
        }

        return found;
    }
}

public sealed class GivePaperHandler(
    IPaperStore papers, IRiderStore riders, OwnRiderRoom room, IPaperCatalog catalog, PaperTaker taker)
    : IRequestHandler<GivePaper, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(GivePaper request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await room.FindAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnRider>(found.Errors);
        }

        var kind = catalog.Find(request.Kind)!;
        var vehicles = await riders.ListVehiclesAsync(room.AccountId, cancellationToken);
        var vehicle = kind.Of == PaperOwner.Vehicle
            ? vehicles.SingleOrDefault(own => own.Id.Value == request.VehicleId)
            : null;

        if (kind.Of == PaperOwner.Vehicle && vehicle is null)
        {
            return new Error(RiderErrorCodes.UnknownVehicle, ErrorKind.NotFound, "vehicleId");
        }

        var known = await papers.ListAsync(room.AccountId, cancellationToken);
        var isBeingChecked = found.Value.IsBeingChecked;
        var keeper = new PaperKeeper(room.AccountId, isBeingChecked, isBeingChecked || found.Value.WasApproved);
        var taken = await taker.ReplaceAsync(request, kind, vehicle?.Id, keeper, known, cancellationToken);

        if (!taken.Succeeded)
        {
            return Result.Failure<OwnRider>(taken.Errors);
        }

        return await room.ShowAsync(found.Value, vehicles, [.. known.Union([taken.Value])], cancellationToken);
    }
}
