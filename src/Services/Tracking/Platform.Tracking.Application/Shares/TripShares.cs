using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Domain.Shares;

namespace Platform.Tracking.Application.Shares;

public static class ShareErrorCodes
{
    public const string TooMany = "ride_links.too_many";
    public const string Over = "ride_links.over";
    public const string Unknown = "ride_links.unknown";
}

public sealed record SharePage(string Address)
{
    public string Of(string code) => $"{Address}#{code}";
}

public interface IShareStore
{
    Task<IReadOnlyList<TripShare>> ListAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken);

    Task<TripShare?> FindAsync(TripShareId id, CancellationToken cancellationToken);

    Task<TripShare?> FindAsync(byte[] codeHash, CancellationToken cancellationToken);

    void Add(TripShare share);

    void Remove(TripShare share);

    Task ForgetTripAsync(Guid tripId, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record NewShare(Guid Id, string Link);

public sealed record ShareTrip(Guid TripId) : ICommand<NewShare>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ShareTripHandler(
    LiveTripReader reader, IMeetingStore meetings, IShareStore shares, SharePage page, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ShareTrip, NewShare>
{
    public async Task<Result<NewShare>> HandleAsync(ShareTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await meetings.LockAsync(request.TripId, cancellationToken);

        if (await reader.FindAsync(request.TripId, cancellationToken) is null)
        {
            return new Error(MeetingErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var account = user.AccountId!.Value;
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TrackingSettings.MostLinks);

        if ((await shares.ListAsync(request.TripId, account, cancellationToken)).Count >= most)
        {
            return new Error(ShareErrorCodes.TooMany, ErrorKind.Conflict, details: new Dictionary<string, object> { ["most"] = most });
        }

        var code = LinkCode.Create();
        var share = new TripShare(new TripShareId(Guid.CreateVersion7()), request.TripId, account, LinkCode.Hash(code), clock.GetUtcNow());
        shares.Add(share);
        return new NewShare(share.Id.Value, page.Of(code));
    }
}

public sealed record OwnShare(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? SeenAt);

public sealed record ListShares(Guid Id) : IQuery<IReadOnlyList<OwnShare>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListSharesHandler(IShareStore shares, ICurrentUser user) : IRequestHandler<ListShares, IReadOnlyList<OwnShare>>
{
    public async Task<Result<IReadOnlyList<OwnShare>>> HandleAsync(ListShares request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Result.Success<IReadOnlyList<OwnShare>>(
            [.. (await shares.ListAsync(request.Id, user.AccountId!.Value, cancellationToken))
                .Select(share => new OwnShare(share.Id.Value, share.CreatedAt, share.SeenAt))]);
    }
}

public sealed record StopShare(Guid Id) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopShareHandler(IShareStore shares, ICurrentUser user) : IRequestHandler<StopShare, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopShare request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await shares.FindAsync(new TripShareId(request.Id), cancellationToken) is not { } share || share.AccountId != user.AccountId)
        {
            return new Error(ShareErrorCodes.Unknown, ErrorKind.NotFound);
        }

        shares.Remove(share);
        return Unit.Value;
    }
}

public sealed record SharedTrip(MeetingState State, SeenPlace? Rider, DateTimeOffset? ArrivesAt);

public sealed record SeeSharedTrip(string? Code) : ICommand<SharedTrip>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class SeeSharedTripHandler(IShareStore shares, IMeetingStore meetings, LiveTripReader reader, TimeProvider clock)
    : IRequestHandler<SeeSharedTrip, SharedTrip>
{
    public async Task<Result<SharedTrip>> HandleAsync(SeeSharedTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrEmpty(request.Code)
            || await shares.FindAsync(LinkCode.Hash(request.Code), cancellationToken) is not { } share
            || await meetings.FindAsync(share.TripId, cancellationToken) is not { } meeting
            || meeting.SideOf(share.AccountId) is null)
        {
            return new Error(ShareErrorCodes.Over, ErrorKind.NotFound);
        }

        var seen = await reader.ReadAsync(meeting, MeetingSide.Customer, cancellationToken);

        if (!seen.Succeeded)
        {
            return Result.Failure<SharedTrip>(seen.Errors);
        }

        share.See(clock.GetUtcNow());
        return new SharedTrip(meeting.State, seen.Value.Other, seen.Value.Meeting?.ArrivesAt);
    }
}

public sealed class ShareNews(IShareStore shares)
{
    public async Task LearnAsync(TripShareId id, Guid tripId, Guid accountId, byte[] codeHash, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (await shares.FindAsync(id, cancellationToken) is null)
        {
            shares.Add(new TripShare(id, tripId, accountId, codeHash, at));
        }
    }
}
