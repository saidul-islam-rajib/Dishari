using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Application.Areas;

public sealed record AreaForTeam(
    Guid Id,
    string Name,
    IReadOnlyList<Place> Corners,
    IReadOnlyList<string> Kinds,
    IReadOnlyList<OpeningHours> Hours,
    AreaPause? Pause,
    int Version)
{
    internal static AreaForTeam Of(RideArea area) =>
        new(area.Id.Value, area.Name, area.Corners, area.Kinds, area.Hours, area.Pause, area.Version);
}

public sealed record AreasForTeam(IReadOnlyList<RideKind> Kinds, IReadOnlyList<AreaForTeam> Areas);

public sealed record ListAreas : IQuery<AreasForTeam>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewAreas);
}

public sealed class ListAreasHandler(IAreaStore areas, IRideKinds kinds) : IRequestHandler<ListAreas, AreasForTeam>
{
    public async Task<Result<AreasForTeam>> HandleAsync(ListAreas request, CancellationToken cancellationToken) =>
        new AreasForTeam(kinds.All, [.. (await areas.ListAsync(cancellationToken)).Select(AreaForTeam.Of)]);
}

public sealed record SaveArea : ICommand<AreaForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeAreas);

    public Guid Id { get; init; }

    public string? Name { get; init; }

    public IReadOnlyList<Place>? Corners { get; init; }

    public IReadOnlyList<string>? Kinds { get; init; }

    public IReadOnlyList<OpeningHours>? Hours { get; init; }

    public int Version { get; init; }

    public string? Reason { get; init; }

    public AuditSubject Audit => new("ride_areas.save", Id.ToString(), Reason);

    internal AreaDetails ToDetails() => new()
    {
        Name = Name!.Trim(),
        Corners = [.. Corners!.Select(corner => Place.Create(corner.Latitude, corner.Longitude))],
        Kinds = Kinds ?? [],
        Hours = Hours ?? [],
    };
}

public sealed class SaveAreaValidator : AbstractValidator<SaveArea>
{
    private const int LongestName = 100;
    private const int FewestCorners = 3;
    private const int MostCorners = 500;
    private const int MostHours = 28;

    public SaveAreaValidator(IRideKinds kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Corners).Cascade(CascadeMode.Stop)
            .Must(corners => corners?.Distinct().Count() >= FewestCorners).WithErrorCode(RequestErrorCodes.Required)
            .Must(corners => corners!.Count <= MostCorners).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(corners => corners!.All(corner => corner?.IsReal == true)).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Kinds)
            .Must(chosen => chosen is null || chosen.All(key => kinds.All.Any(kind => kind.Key == key)))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Hours).Cascade(CascadeMode.Stop)
            .Must(hours => hours is null || hours.Count <= MostHours).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(hours => hours is null || hours.All(one => one is not null && Enum.IsDefined(one.Day)))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class SaveAreaHandler(IAreaStore areas) : IRequestHandler<SaveArea, AreaForTeam>
{
    public async Task<Result<AreaForTeam>> HandleAsync(SaveArea request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new RideAreaId(request.Id);
        var area = await areas.FindAsync(id, cancellationToken);

        if ((area?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (area is null)
        {
            area = new RideArea(id, request.ToDetails());
            areas.Add(area);
        }
        else
        {
            area.Change(request.ToDetails());
        }

        return AreaForTeam.Of(area);
    }
}

public sealed record PauseArea(Guid Id, string? Note, DateTimeOffset? Until, int Version, string? Reason)
    : ICommand<AreaForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.PauseAreas);

    public AuditSubject Audit => new("ride_areas.pause", Id.ToString(), Reason);
}

public sealed class PauseAreaValidator : AbstractValidator<PauseArea>
{
    private const int LongestNote = 200;

    public PauseAreaValidator(TimeProvider clock)
    {
        RuleFor(request => request.Note).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestNote).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Until).Must(until => until is null || until > clock.GetUtcNow())
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class PauseAreaHandler(IAreaStore areas) : IRequestHandler<PauseArea, AreaForTeam>
{
    public async Task<Result<AreaForTeam>> HandleAsync(PauseArea request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await areas.TakeAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<AreaForTeam>(found.Errors);
        }

        found.Value.Stop(new AreaPause(request.Note!.Trim(), request.Until?.ToUniversalTime()));
        return AreaForTeam.Of(found.Value);
    }
}

public sealed record ReopenArea(Guid Id, int Version, string? Reason) : ICommand<AreaForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.PauseAreas);

    public AuditSubject Audit => new("ride_areas.reopen", Id.ToString(), Reason);
}

public sealed class ReopenAreaHandler(IAreaStore areas) : IRequestHandler<ReopenArea, AreaForTeam>
{
    public async Task<Result<AreaForTeam>> HandleAsync(ReopenArea request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await areas.TakeAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<AreaForTeam>(found.Errors);
        }

        found.Value.GoOn();
        return AreaForTeam.Of(found.Value);
    }
}

internal static class AreaFinding
{
    public static async Task<Result<RideArea>> TakeAsync(
        this IAreaStore areas, Guid id, int version, CancellationToken cancellationToken) =>
        await areas.FindAsync(new RideAreaId(id), cancellationToken) switch
        {
            null => new Error(AreaErrorCodes.Unknown, ErrorKind.NotFound, "id"),
            { } area when area.Version != version => new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict),
            { } area => area,
        };
}
