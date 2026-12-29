using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Roads;

public sealed record RoadRideView(Guid Id, int NewLines, int BetterLines, LaneScore Lane)
{
    public static RoadRideView From(RoadRide ride)
    {
        ArgumentNullException.ThrowIfNull(ride);
        return new RoadRideView(ride.Id.Value, ride.NewLines, ride.BetterLines, ride.Lane);
    }
}

public sealed record LearnRoads(Guid Id, IReadOnlyList<RidePart>? Parts, string? Reason) : ICommand<RoadRideView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRoads);

    public AuditSubject Audit => new("roads.learn", Id.ToString(), Reason);
}

public sealed class LearnRoadsValidator : AbstractValidator<LearnRoads>
{
    public LearnRoadsValidator(DangerRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var limits = rules.Limits.Roads;
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Parts).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(parts => parts!.All(part => part?.Fixes is not null && part.Fixes.All(fix => fix is not null)))
            .WithErrorCode(RequestErrorCodes.Required)
            .Must(parts => parts!.All(part => Enum.IsDefined(part.Road) && Enum.IsDefined(part.Height)))
            .WithErrorCode(RequestErrorCodes.WrongFormat)
            .Must(parts => parts!.All(part => part.Kept?.IsOnRoad(limits.MostLanes) ?? true))
            .WithErrorCode(RoadErrorCodes.WrongLane)
            .Must(parts => parts!.Count <= limits.MaximumParts
                && parts.Sum(part => (long)part.Fixes.Count) <= limits.MaximumFixes)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class LearnRoadsHandler(
    IRoadStore roads,
    DangerRules rules,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<LearnRoads, RoadRideView>
{
    public async Task<Result<RoadRideView>> HandleAsync(LearnRoads request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new RoadRideId(request.Id);

        if (await roads.FindRideAsync(id, cancellationToken) is { } known)
        {
            return known.AddedBy == user.AccountId
                ? RoadRideView.From(known)
                : new Error(RoadErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        var now = clock.GetUtcNow();
        var values = await settings.ReadAsync(cancellationToken);
        var trust = new LaneTrust(
            (double)values.Number(LiveSettings.LaneSurePercent) / 100, (double)values.Number(LiveSettings.LineErrorMetres));
        var lines = await roads.ListToChangeAsync(cancellationToken);
        var lane = new LaneMeter(rules.Limits.Roads, trust).Measure(request.Parts!, lines);
        var learned = new RoadLearner(rules.Limits.Roads, rules.Area).Learn(request.Parts!, lines, identifiers.Next, now);

        if (learned.New.Count + learned.Better.Count == 0)
        {
            return new Error(RoadErrorCodes.NothingLearned, ErrorKind.Invalid, "parts");
        }

        foreach (var line in learned.New)
        {
            roads.Add(line);
        }

        var ride = new RoadRide(id, user.AccountId!.Value, now, learned, lane);
        roads.Add(ride);
        return RoadRideView.From(ride);
    }
}
