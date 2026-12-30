using Platform.Application;
using Platform.Domain;

namespace Platform.Rides.Application.Changes;

public interface IChangeSignals
{
    Task TellAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface IChangeFeed
{
    IAsyncEnumerable<string> FollowAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record ChangeStream(IAsyncEnumerable<string> Changes);

public sealed record FollowChanges : IQuery<ChangeStream>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class FollowChangesHandler(IChangeFeed feed, ICurrentUser user) : IRequestHandler<FollowChanges, ChangeStream>
{
    public Task<Result<ChangeStream>> HandleAsync(FollowChanges request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new ChangeStream(feed.FollowAsync(user.AccountId!.Value, cancellationToken))));
}
