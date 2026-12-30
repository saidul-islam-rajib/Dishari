using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Domain.Checks;

namespace Platform.Payments.Application.Checks;

public sealed record ReadChecks : IQuery<CheckRoom>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ReadChecksHandler(CheckDesk desk) : IRequestHandler<ReadChecks, CheckRoom>
{
    public async Task<Result<CheckRoom>> HandleAsync(ReadChecks request, CancellationToken cancellationToken) =>
        await desk.ShowAsync(cancellationToken);
}

public sealed record CloseDifference(Guid Id, string? Reason) : ICommand<CheckRoom>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CloseDifferences);

    public AuditSubject Audit => new("daily_check.close", Id.ToString(), Reason);
}

public sealed class CloseDifferenceHandler(ICheckStore checks, CheckDesk desk, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<CloseDifference, CheckRoom>
{
    public async Task<Result<CheckRoom>> HandleAsync(CloseDifference request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await checks.FindAsync(request.Id, cancellationToken) is not { } difference)
        {
            return new Error(CheckErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var closed = difference.Close(user.AccountId!.Value, request.Reason!, clock.GetUtcNow());
        return closed.Succeeded ? await desk.ShowAsync(cancellationToken) : Result.Failure<CheckRoom>(closed.Errors);
    }
}
