using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Domain.Offices;

namespace Platform.Support.Application.Offices;

public sealed record OfficeForTeam(
    Guid Id,
    string Name,
    string Address,
    IReadOnlyList<OfficeHours> Hours,
    IReadOnlyList<DateOnly> ClosedOn,
    int VisitsAtOnce,
    int Version)
{
    internal static OfficeForTeam Of(SupportOffice office) => new(
        office.Id.Value, office.Name, office.Address, office.Hours, office.ClosedOn, office.VisitsAtOnce, office.Version);
}

public sealed record ListOffices : IQuery<IReadOnlyList<OfficeForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageVisits);
}

public sealed class ListOfficesHandler(IOfficeStore offices) : IRequestHandler<ListOffices, IReadOnlyList<OfficeForTeam>>
{
    public async Task<Result<IReadOnlyList<OfficeForTeam>>> HandleAsync(ListOffices request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<OfficeForTeam>>([.. (await offices.ListAsync(cancellationToken)).Select(OfficeForTeam.Of)]);
}

public sealed record SaveOffice : ICommand<OfficeForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeOffices);

    public Guid Id { get; init; }

    public string? Name { get; init; }

    public string? Address { get; init; }

    public IReadOnlyList<OfficeHours>? Hours { get; init; }

    public IReadOnlyList<DateOnly>? ClosedOn { get; init; }

    public int VisitsAtOnce { get; init; }

    public int Version { get; init; }

    public string? Reason { get; init; }

    public AuditSubject Audit => new("support_offices.save", Id.ToString(), Reason);

    internal OfficeDetails ToDetails() => new()
    {
        Name = Name!.Trim(),
        Address = Address!.Trim(),
        Hours = Hours ?? [],
        ClosedOn = ClosedOn ?? [],
        VisitsAtOnce = VisitsAtOnce,
    };
}

public sealed class SaveOfficeValidator : AbstractValidator<SaveOffice>
{
    private const int LongestText = 200;
    private const int MostHours = 28;
    private const int MostClosedDays = 366;
    private const int MostAtOnce = 100;

    public SaveOfficeValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Address).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.VisitsAtOnce).InclusiveBetween(1, MostAtOnce).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.ClosedOn).Must(days => days is null || days.Count <= MostClosedDays)
            .WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Hours).Cascade(CascadeMode.Stop)
            .Must(hours => hours is null || hours.Count <= MostHours).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(hours => hours is null || hours.All(IsReal)).WithErrorCode(RequestErrorCodes.WrongFormat)
            .Must(hours => hours is null || !hours.Any(one => hours.Any(other => Overlap(one, other))))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }

    private static bool IsReal(OfficeHours? hours) => hours is not null && Enum.IsDefined(hours.Day) && hours.From < hours.To;

    private static bool Overlap(OfficeHours one, OfficeHours other) =>
        !ReferenceEquals(one, other) && one.Day == other.Day && one.From < other.To && other.From < one.To;
}

public sealed class SaveOfficeHandler(IOfficeStore offices, OfficeTimes times, TimeProvider clock)
    : IRequestHandler<SaveOffice, OfficeForTeam>
{
    public async Task<Result<OfficeForTeam>> HandleAsync(SaveOffice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new SupportOfficeId(request.Id);
        await offices.LockAsync(request.Id, cancellationToken);
        var office = await offices.FindAsync(id, cancellationToken);

        if ((office?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (office is null)
        {
            office = new SupportOffice(id, request.ToDetails());
            offices.Add(office);
            return OfficeForTeam.Of(office);
        }

        var changed = new SupportOffice(id, request.ToDetails());
        var outside = 0;

        foreach (var visit in await offices.ListBookedAsync(id, clock.GetUtcNow(), cancellationToken))
        {
            outside += await times.HoldsAsync(changed, visit.StartsAt, cancellationToken) ? 0 : 1;
        }

        if (outside > 0)
        {
            return new Error(
                OfficeErrorCodes.VisitsOutside,
                ErrorKind.Conflict,
                details: new Dictionary<string, object> { ["count"] = outside });
        }

        office.Change(request.ToDetails());
        return OfficeForTeam.Of(office);
    }
}
