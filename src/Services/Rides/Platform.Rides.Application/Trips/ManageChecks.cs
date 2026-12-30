using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record CheckForTeam(Guid Id, CheckRule Rule, int Version)
{
    internal static CheckForTeam Of(CheckCase check) => new(check.Id.Value, check.Rule, check.Version);
}

public sealed record ListChecks : IQuery<IReadOnlyList<CheckForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageChecks);
}

public sealed class ListChecksHandler(ITripStore trips) : IRequestHandler<ListChecks, IReadOnlyList<CheckForTeam>>
{
    public async Task<Result<IReadOnlyList<CheckForTeam>>> HandleAsync(ListChecks request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<CheckForTeam>>([.. (await trips.ListCasesAsync(cancellationToken)).Select(CheckForTeam.Of)]);
}

public sealed record SaveCheck(Guid Id, CheckRule? Rule, int Version, string? Reason) : ICommand<CheckForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageChecks);

    public AuditSubject Audit => new("ride_checks.save", Id.ToString(), Reason);
}

public sealed class SaveCheckValidator : AbstractValidator<SaveCheck>
{
    private const int LongestName = 100;
    private const int MostRides = 1000;

    public SaveCheckValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Rule).NotNull().WithErrorCode(RequestErrorCodes.Required);
        When(request => request.Rule is not null, () =>
        {
            RuleFor(request => request.Rule!.Name).Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
                .MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
            RuleFor(request => request.Rule!.LeastPaisa).GreaterThanOrEqualTo(0).WithErrorCode(RequestErrorCodes.OutOfRange);
            RuleFor(request => request.Rule!.RidesBelow).InclusiveBetween(1, MostRides).WithErrorCode(RequestErrorCodes.OutOfRange);
        });
    }
}

public sealed class SaveCheckHandler(ITripStore trips) : IRequestHandler<SaveCheck, CheckForTeam>
{
    public async Task<Result<CheckForTeam>> HandleAsync(SaveCheck request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new CheckCaseId(request.Id);
        var check = await trips.FindCaseAsync(id, cancellationToken);

        if ((check?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (check is null)
        {
            check = new CheckCase(id, request.Rule!);
            trips.Add(check);
        }
        else
        {
            check.Change(request.Rule!);
        }

        return CheckForTeam.Of(check);
    }
}

public sealed record RemoveCheck(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageChecks);

    public AuditSubject Audit => new("ride_checks.remove", Id.ToString(), Reason);
}

public sealed class RemoveCheckHandler(ITripStore trips) : IRequestHandler<RemoveCheck, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveCheck request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await trips.FindCaseAsync(new CheckCaseId(request.Id), cancellationToken) is not { } check)
        {
            return new Error(TripErrorCodes.UnknownCase, ErrorKind.NotFound, "id");
        }

        trips.Remove(check);
        return Unit.Value;
    }
}
