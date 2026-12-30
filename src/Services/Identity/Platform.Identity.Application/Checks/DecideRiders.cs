using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Checks;

public sealed class RiderDesk(CheckDesk desk, IRiderStore riders, IPaperStore papers, ReadinessReader readiness, TimeProvider clock)
{
    public async Task<Result<PersonForTeam>> DecideAsync(
        Guid accountId, Func<RiderProfile, Guid, DateTimeOffset, Result> decide, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decide);
        var person = await desk.FindAsync(accountId, cancellationToken);

        if (!person.Succeeded)
        {
            return Result.Failure<PersonForTeam>(person.Errors);
        }

        if (await riders.FindAsync(accountId, cancellationToken) is not { } rider)
        {
            return new Error(RiderErrorCodes.WrongState, ErrorKind.Conflict);
        }

        var decided = decide(rider, desk.MemberId, clock.GetUtcNow());
        return decided.Succeeded
            ? await desk.ShowAsync(person.Value, cancellationToken)
            : Result.Failure<PersonForTeam>(decided.Errors);
    }

    public async Task<bool> AreAllGoodAsync(Guid accountId, CancellationToken cancellationToken) =>
        await riders.FindAsync(accountId, cancellationToken) is { } rider
        && await readiness.ReadAsync(
            rider,
            await riders.ListVehiclesAsync(accountId, cancellationToken),
            await papers.ListAsync(accountId, cancellationToken),
            cancellationToken) is { AreAllGood: true };
}

public sealed record ApproveRider(Guid AccountId) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideRiders);

    public AuditSubject Audit => new("riders.approve", AccountId.ToString(), null) { NeedsReason = false };
}

public sealed class ApproveRiderHandler(RiderDesk desk) : IRequestHandler<ApproveRider, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(ApproveRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var areGood = await desk.AreAllGoodAsync(request.AccountId, cancellationToken);
        return await desk.DecideAsync(
            request.AccountId, (rider, by, now) => rider.Approve(areGood, by, now), cancellationToken);
    }
}

public sealed record RefuseRider(Guid AccountId, string? Reason) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideRiders);

    public AuditSubject Audit => new("riders.refuse", AccountId.ToString(), Reason);
}

public sealed class RefuseRiderHandler(RiderDesk desk, IPaperStore papers) : IRequestHandler<RefuseRider, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(RefuseRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var own = await papers.ListAsync(request.AccountId, cancellationToken);
        return await desk.DecideAsync(request.AccountId, Refuse, cancellationToken);

        Result Refuse(RiderProfile rider, Guid by, DateTimeOffset now)
        {
            var refused = rider.Refuse(request.Reason!.Trim(), by, now);

            if (refused.Succeeded)
            {
                foreach (var paper in own)
                {
                    paper.GiveBack();
                }
            }

            return refused;
        }
    }
}

public sealed record StopRider(Guid AccountId, string? Reason) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideRiders);

    public AuditSubject Audit => new("riders.stop", AccountId.ToString(), Reason);
}

public sealed class StopRiderHandler(RiderDesk desk) : IRequestHandler<StopRider, PersonForTeam>
{
    public Task<Result<PersonForTeam>> HandleAsync(StopRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.DecideAsync(
            request.AccountId, (rider, by, now) => rider.Stop(request.Reason!.Trim(), by, now), cancellationToken);
    }
}

public sealed record ResumeRider(Guid AccountId, string? Reason) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideRiders);

    public AuditSubject Audit => new("riders.resume", AccountId.ToString(), Reason);
}

public sealed class ResumeRiderHandler(RiderDesk desk) : IRequestHandler<ResumeRider, PersonForTeam>
{
    public Task<Result<PersonForTeam>> HandleAsync(ResumeRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.DecideAsync(request.AccountId, (rider, by, now) => rider.Resume(by, now), cancellationToken);
    }
}

public sealed record MarkWoman(Guid AccountId, bool? IsWoman) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("people.mark", AccountId.ToString(), null) { NeedsReason = false };
}

public sealed class MarkWomanHandler(CheckDesk desk) : IRequestHandler<MarkWoman, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(MarkWoman request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.AccountId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<PersonForTeam>(found.Errors);
        }

        found.Value.Mark(request.IsWoman);
        return await desk.ShowAsync(found.Value, cancellationToken);
    }
}
