using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Charges;

public interface IAskingTimes
{
    TimeSpan SoonestAgain { get; }

    TimeSpan GiveUpAfter { get; }
}

public sealed class ChargeAsker(
    IChargeStore charges,
    ChargeDesk desk,
    CardDesk cards,
    IPaymentCompany company,
    IPauses pauses,
    IAskingTimes times,
    IUnitOfWork work,
    TimeProvider clock)
{
    private const int AtOnce = 50;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var id in await charges.ListDueAsync(clock.GetUtcNow(), AtOnce, cancellationToken))
        {
            await AskAsync(id, cancellationToken);
        }

        foreach (var id in await charges.ListEndedAsync(clock.GetUtcNow(), AtOnce, cancellationToken))
        {
            await SaveAsync(token => desk.ExpireAsync(id, token), cancellationToken);
        }
    }

    public async Task HearAsync(ChargeTryId id, CancellationToken cancellationToken)
    {
        if (await charges.ReadTryAsync(id, cancellationToken) is not { IsPaid: false, ByHand: false } attempt)
        {
            return;
        }

        var soonest = (attempt.AskedAt ?? DateTimeOffset.MinValue) + times.SoonestAgain;

        if (soonest <= clock.GetUtcNow())
        {
            await AskAsync(id, cancellationToken);
        }
        else if (attempt.NextAt is not { } next || next > soonest)
        {
            await SaveAsync(
                async token => (await charges.FindTryAsync(id, token))?.AskAgain(soonest), cancellationToken);
        }
    }

    private async Task AskAsync(ChargeTryId id, CancellationToken cancellationToken)
    {
        if (await charges.ReadTryAsync(id, cancellationToken) is { ByHand: true })
        {
            await SaveAsync(token => LeaveAsync(id, token), cancellationToken);
            return;
        }

        if (!company.IsOpen)
        {
            return;
        }

        var word = await ReadAsync(id, cancellationToken);
        await SaveAsync(token => ApplyAsync(id, word, token), cancellationToken);
    }

    private async Task LeaveAsync(ChargeTryId id, CancellationToken cancellationToken)
    {
        if (await charges.ReadTryAsync(id, cancellationToken) is { } known
            && await charges.TakeAsync(known.ChargeId, cancellationToken) is not null
            && await charges.FindTryAsync(id, cancellationToken) is { } attempt)
        {
            attempt.End(isLeft: true, clock.GetUtcNow());
        }
    }

    private async Task ApplyAsync(ChargeTryId id, CompanyWord word, CancellationToken cancellationToken)
    {
        if (await charges.ReadTryAsync(id, cancellationToken) is not { } known
            || await charges.TakeAsync(known.ChargeId, cancellationToken) is not { } charge
            || await charges.FindTryAsync(id, cancellationToken) is not { IsPaid: false } attempt)
        {
            return;
        }

        var now = clock.GetUtcNow();

        switch (word)
        {
            case { Answer: CompanyAnswer.Paid, CompanyNumber: { } number }:
                await desk.ArriveAsync(charge, attempt, word.Paisa, number, cancellationToken);

                if (attempt.KeepsCard && word.Card is { } card)
                {
                    await cards.KeepAsync(charge.PayerId, attempt.Way, card, cancellationToken);
                }

                break;
            case { Answer: CompanyAnswer.Refused }:
                attempt.End(isLeft: false, now);
                break;
            case { Answer: CompanyAnswer.Started or CompanyAnswer.Unknown }
                when attempt.State != TryState.Waiting && charge.LastMoment + times.GiveUpAfter <= now:
                attempt.End(isLeft: true, now);
                break;
            default:
                attempt.Wait(word.Answer == CompanyAnswer.Waiting, now, now + pauses.After(attempt.Asked));
                break;
        }
    }

    private async Task<CompanyWord> ReadAsync(ChargeTryId id, CancellationToken cancellationToken)
    {
        try
        {
            return await company.AskAsync(id.Value, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return new CompanyWord(CompanyAnswer.Silent);
        }
    }

    private Task<Result<Unit>> SaveAsync(Func<CancellationToken, Task> change, CancellationToken cancellationToken) => work.ExecuteAsync(
        async token =>
        {
            await change(token);
            return Result.Success(Unit.Value);
        },
        keepChangesOnFailure: false,
        cancellationToken);
}
