using Platform.Application;
using Platform.Domain;
using Platform.Talk.Application.Calls;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public sealed class PushWork(
    INoticeStore notices,
    INewsStore news,
    IPhoneBook phones,
    INoticeKinds kinds,
    ICallStore calls,
    IPushCompany company,
    IMessageTexts texts,
    IPersonalData personalData,
    ISettings settings,
    IUnitOfWork work,
    TimeProvider clock)
{
    private const string LockScreenKind = "lock_screen";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.PushesAtOnce);

        foreach (var id in await notices.ListDueAsync(clock.GetUtcNow(), most, cancellationToken))
        {
            await DoAsync(id.Value, token => PushAsync(id, token), cancellationToken);
        }

        foreach (var id in await phones.ListWaitingScreensAsync(most, cancellationToken))
        {
            await DoAsync(id.Value, token => ShowAsync(id, token), cancellationToken);
        }

        if (await news.FindUnpushedAsync(clock.GetUtcNow(), cancellationToken) is { } unpushed)
        {
            await DoAsync(unpushed.Value, token => PushAsync(unpushed, most, token), cancellationToken);
        }
    }

    private Task<Result<Unit>> DoAsync(Guid id, Func<CancellationToken, Task> push, CancellationToken cancellationToken) => work.ExecuteAsync(
        async token =>
        {
            await notices.LockAsync(id, token);
            await push(token);
            return Result.Success(Unit.Value);
        },
        keepChangesOnFailure: false,
        cancellationToken);

    private async Task PushAsync(NoticeId id, CancellationToken cancellationToken)
    {
        if (await notices.FindAsync(id, cancellationToken) is not { Push: PushState.Waiting } notice)
        {
            return;
        }

        var kind = kinds.Find(notice.Kind);

        if (clock.GetUtcNow() - notice.DueAt > kind.GoodFor || !await IsNeededAsync(notice, kind, cancellationToken))
        {
            notice.Settle(PushState.Late);
            return;
        }

        var own = await phones.ListAsync(notice.AccountId, cancellationToken);
        var answers = new List<PushAnswer>();

        foreach (var phone in own)
        {
            answers.Add(await SendAsync(
                phone,
                new PushMessage(
                    phone.System,
                    personalData.Reveal(phone.AddressContent),
                    notice.SubjectId,
                    notice.Kind,
                    texts.Write(phone.Language, NoticeKeys.TitleOf(notice.Kind)),
                    texts.Write(phone.Language, NoticeKeys.TextOf(notice.Kind)),
                    kind.IsLoud),
                cancellationToken));
        }

        if (answers.Contains(PushAnswer.Arrived))
        {
            notice.Settle(PushState.Sent);
        }
        else if (!answers.Contains(PushAnswer.TryAgain))
        {
            notice.Settle(PushState.NoPhone);
        }
    }

    private async Task<bool> IsNeededAsync(Notice notice, NoticeKind kind, CancellationToken cancellationToken) => notice.ReadAt is null && kind.Needs switch
    {
        NoticeNeed.Ride => await notices.IsRideRunningAsync(notice.SubjectId, notice.AccountId, cancellationToken),
        NoticeNeed.Ringing => await calls.FindAsync(new CallId(notice.SubjectId), cancellationToken) is { State: CallState.Ringing },
        _ => true,
    };

    private async Task<PushAnswer> SendAsync(PushPhone phone, PushMessage message, CancellationToken cancellationToken)
    {
        var answer = await company.SendAsync(message, cancellationToken);

        if (answer == PushAnswer.PhoneGone)
        {
            phones.Remove(phone);
        }

        return answer;
    }

    private async Task ShowAsync(LockScreenId id, CancellationToken cancellationToken)
    {
        if (await phones.FindScreenAsync(id, cancellationToken) is not { IsWaiting: true } screen)
        {
            return;
        }

        var answer = await company.SendAsync(
            new PushMessage(
                screen.System,
                personalData.Reveal(screen.AddressContent),
                screen.RideId,
                LockScreenKind,
                null,
                null,
                IsLoud: false,
                new ScreenNews(screen.RideId, screen.Step, screen.ArrivesAt)),
            cancellationToken);

        if (answer == PushAnswer.PhoneGone || (answer == PushAnswer.Arrived && screen.Step == LockScreenStep.Over))
        {
            phones.Remove(screen);
        }
        else if (answer == PushAnswer.Arrived)
        {
            screen.Settle();
        }
    }

    private async Task PushAsync(NewsId id, int most, CancellationToken cancellationToken)
    {
        if (await news.FindAsync(id, cancellationToken) is not { IsPushed: false } item || item.IsOver(clock.GetUtcNow()))
        {
            return;
        }

        var found = await phones.ListAfterAsync(item.PushedUpTo, item.Group == NoticeGroup.Offers, most, cancellationToken);

        foreach (var phone in found)
        {
            var (title, text) = item.In(phone.Language);
            await SendAsync(
                phone,
                new PushMessage(phone.System, personalData.Reveal(phone.AddressContent), id.Value, NewsKinds.Of(item.Group), title, text, IsLoud: false),
                cancellationToken);
        }

        item.PushTo(found.Count == 0 ? null : found[^1].Id.Value);
    }
}
