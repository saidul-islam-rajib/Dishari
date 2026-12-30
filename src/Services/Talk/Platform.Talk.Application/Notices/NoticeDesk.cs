using Platform.Application;
using Platform.Domain;
using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public sealed class NoticeDesk(INoticeStore notices, INoticeKinds kinds, IChangeSignals changes, IIdentifierSource identifiers)
{
    public async Task TellAsync(Guid accountId, string kind, Guid subjectId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (await notices.FindLastAsync(accountId, kind, subjectId, cancellationToken) is { Push: PushState.Waiting, ReadAt: null } waiting)
        {
            waiting.Move(at);
            return;
        }

        Add(accountId, kind, subjectId, at);
        await changes.TellAsync(accountId, cancellationToken);
    }

    public async Task PlanAsync(Guid accountId, string kind, Guid subjectId, DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        var known = await notices.FindLastAsync(accountId, kind, subjectId, cancellationToken);

        if (known is null)
        {
            Add(accountId, kind, subjectId, dueAt);
        }
        else if (known.Push == PushState.Waiting)
        {
            known.Move(dueAt);
        }
    }

    public async Task WithdrawAsync(Guid accountId, string kind, Guid subjectId, CancellationToken cancellationToken)
    {
        if (await notices.FindLastAsync(accountId, kind, subjectId, cancellationToken) is { Push: PushState.Waiting } waiting)
        {
            notices.Remove(waiting);
        }
    }

    private void Add(Guid accountId, string kind, Guid subjectId, DateTimeOffset at)
    {
        var known = kinds.Find(kind);
        notices.Add(new Notice(new NoticeId(identifiers.Next()), accountId, kind, known.Group, subjectId, known.IsOnlyPushed, at));
    }
}

public sealed class RideNotices(NoticeDesk desk, IPhoneBook phones, ISettings settings)
{
    public async Task AcceptedAsync(Guid rideId, Guid customerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await desk.TellAsync(customerId, NoticeKeys.Accepted, rideId, at, cancellationToken);
        await ShowAsync(rideId, LockScreenStep.Coming, null, at, cancellationToken);
    }

    public async Task ArrivalAsync(
        Guid rideId, Guid customerId, bool isPickup, DateTimeOffset arrivesAt, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (isPickup)
        {
            var minutes = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.AlmostThereMinutes);
            var due = arrivesAt.AddMinutes(-minutes);
            await desk.PlanAsync(customerId, NoticeKeys.AlmostThere, rideId, due > at ? due : at, cancellationToken);
        }

        await ShowAsync(rideId, isPickup ? LockScreenStep.Coming : LockScreenStep.Riding, arrivesAt, at, cancellationToken);
    }

    public async Task RiderHereAsync(Guid rideId, Guid customerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await desk.WithdrawAsync(customerId, NoticeKeys.AlmostThere, rideId, cancellationToken);
        await desk.TellAsync(customerId, NoticeKeys.RiderHere, rideId, at, cancellationToken);
        await ShowAsync(rideId, LockScreenStep.RiderHere, null, at, cancellationToken);
    }

    public Task StartedAsync(Guid rideId, DateTimeOffset at, CancellationToken cancellationToken) =>
        ShowAsync(rideId, LockScreenStep.Riding, null, at, cancellationToken);

    public async Task RiderLeftAsync(Guid rideId, Guid customerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await desk.WithdrawAsync(customerId, NoticeKeys.AlmostThere, rideId, cancellationToken);
        await desk.TellAsync(customerId, NoticeKeys.RiderLeft, rideId, at, cancellationToken);

        foreach (var screen in await phones.ListScreensAsync(rideId, cancellationToken))
        {
            if (screen.AccountId == customerId)
            {
                screen.SearchAgain(at);
            }
            else
            {
                screen.Show(LockScreenStep.Over, null, at);
            }
        }
    }

    public async Task CancelledAsync(Guid rideId, Guid customerId, Guid riderId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await desk.WithdrawAsync(customerId, NoticeKeys.AlmostThere, rideId, cancellationToken);
        await desk.TellAsync(customerId, NoticeKeys.Cancelled, rideId, at, cancellationToken);
        await desk.TellAsync(riderId, NoticeKeys.Cancelled, rideId, at, cancellationToken);
        await ShowAsync(rideId, LockScreenStep.Over, null, at, cancellationToken);
    }

    public async Task FinishedAsync(Guid rideId, Guid customerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await desk.TellAsync(customerId, NoticeKeys.Finished, rideId, at, cancellationToken);
        await ShowAsync(rideId, LockScreenStep.Over, null, at, cancellationToken);
    }

    private async Task ShowAsync(Guid rideId, LockScreenStep step, DateTimeOffset? arrivesAt, DateTimeOffset at, CancellationToken cancellationToken)
    {
        foreach (var screen in await phones.ListScreensAsync(rideId, cancellationToken))
        {
            screen.Show(step, arrivesAt, at);
        }
    }
}
