using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Checks;

namespace Platform.Payments.Application.Checks;

public sealed record MoneySituation(long CompanyPaisa, long OnTheWayPaisa, long OwedPaisa, long PromisedPaisa, long FeesPaisa)
{
    public bool IsLow => OwedPaisa + PromisedPaisa > 0 && CompanyPaisa + OnTheWayPaisa < OwedPaisa + PromisedPaisa;
}

public interface ICheckStore
{
    Task<DateOnly?> FindLastDayAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CheckedDay>> ListDaysAsync(int most, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, long>> ReadBookedAsync(
        IReadOnlyCollection<Guid> numbers, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListNumbersAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<bool> HasSettledAsync(string number, CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ListKnownAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken);

    Task<IReadOnlyList<Difference>> ListOpenAsync(int most, CancellationToken cancellationToken);

    Task<Difference?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<MoneySituation> ReadSituationAsync(CancellationToken cancellationToken);

    Task<MoneyStand> ReadStandAsync(CancellationToken cancellationToken);

    Task LockAsync(CancellationToken cancellationToken);

    void Add(Difference difference);

    void Add(CheckedDay day);
}

public sealed class SettlementDesk(
    IBankLineStore lines, IPaymentCompany company, MoneyBook book, IUnitOfWork work, TimeProvider clock)
{
    public const string Subject = "settlement_line";
    private const int AtOnce = 200;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var line in await lines.ListAsync(new BankLineFilter(BankLineState.Open, After: null), AtOnce, cancellationToken))
        {
            if (await company.FindSettlementAsync(line.Text, cancellationToken) is { } settlement && settlement.Net == line.Paisa)
            {
                await work.ExecuteAsync(
                    async token =>
                    {
                        await SettleAsync(line.Id.Value, settlement, token);
                        return Result.Success(Unit.Value);
                    },
                    keepChangesOnFailure: false,
                    cancellationToken);
            }
        }
    }

    private async Task SettleAsync(Guid id, CompanySettlement settlement, CancellationToken cancellationToken)
    {
        await lines.LockAsync(cancellationToken);

        if (await lines.FindAsync(id, cancellationToken) is not { State: BankLineState.Open } line
            || await lines.HasNoteAsync(settlement.Number, cancellationToken))
        {
            return;
        }

        line.Use(id, person: null, clock.GetUtcNow());
        line.NoteDown(settlement.Number);
        var (bank, way, charges) = (new Pot(Purpose.Company), new Pot(Purpose.OnTheWay), new Pot(Purpose.CompanyCharges));
        await book.BookAsync(
            new Subject(Subject, id),
            BookingKind.Settled,
            [
                settlement.Net >= 0 ? new Movement(way, bank, settlement.Net) : new Movement(bank, way, -settlement.Net),
                new Movement(way, charges, settlement.Charge),
            ],
            cancellationToken);
    }
}

public sealed class DailyCheck(
    ICheckStore checks,
    CompanyDesk companyDesk,
    IPaymentCompany company,
    SettlementDesk settlements,
    ISettings settings,
    LocalCalendar calendar,
    IIdentifierSource identifiers,
    IEventPublisher publisher,
    IUnitOfWork work,
    TimeProvider clock)
{
    public const string LowKey = "company_money";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await LookAtMoneyAsync(cancellationToken);

        if (!await companyDesk.IsReadyAsync(cancellationToken))
        {
            return;
        }

        await settlements.RunAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var today = calendar.DayOf(now);
        var hour = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.CheckHour);
        var last = now < calendar.StartOf(today).AddHours(hour) ? today.AddDays(-2) : today.AddDays(-1);

        for (var day = (await checks.FindLastDayAsync(cancellationToken))?.AddDays(1) ?? last; day <= last; day = day.AddDays(1))
        {
            await CheckAsync(day, cancellationToken);
        }
    }

    private async Task CheckAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var (from, to) = (calendar.StartOf(day), calendar.StartOf(day.AddDays(1)));
        var theirs = await company.ListAsync(from, to, cancellationToken);
        var near = await company.ListAsync(from.AddDays(-1), to.AddDays(1), cancellationToken);
        var ours = await checks.ListNumbersAsync(from, to, cancellationToken);
        var booked = await checks.ReadBookedAsync(
            [.. theirs.Select(entry => entry.Number).Union(ours)], cancellationToken);
        List<Found> found = [.. theirs
            .Select(entry => Compare(entry, booked.TryGetValue(entry.Number, out var paisa) ? paisa : null))
            .OfType<Found>()];
        found.AddRange(ours.Except(near.Select(entry => entry.Number))
            .Select(number => new Found(DifferenceKind.MissingAtCompany, number.ToString(), booked.GetValueOrDefault(number), 0)));
        found.AddRange(await ListLateSettlementsAsync(day, cancellationToken));
        await SaveAsync(day, theirs.Count, found, cancellationToken);
    }

    private static Found? Compare(CompanyEntry entry, long? booked) => booked switch
    {
        null => new Found(DifferenceKind.MissingInBook, entry.Number.ToString(), 0, entry.Paisa),
        { } paisa when paisa != entry.Paisa => new Found(DifferenceKind.OtherAmount, entry.Number.ToString(), paisa, entry.Paisa),
        _ => null,
    };

    private async Task<IReadOnlyList<Found>> ListLateSettlementsAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.OnTheWayDays);
        var from = calendar.StartOf(day.AddDays(-days));
        List<Found> late = [];

        foreach (var settlement in await company.ListSettlementsAsync(from, from.AddDays(1), cancellationToken))
        {
            if (!await checks.HasSettledAsync(settlement.Number, cancellationToken))
            {
                late.Add(new Found(DifferenceKind.MissingAtBank, settlement.Number, settlement.Net, 0));
            }
        }

        return late;
    }

    private Task<Result<Unit>> SaveAsync(DateOnly day, int payments, List<Found> found, CancellationToken cancellationToken) => work.ExecuteAsync(
        async token =>
        {
            await checks.LockAsync(token);

            if (await checks.FindLastDayAsync(token) >= day)
            {
                return Result.Success(Unit.Value);
            }

            var known = await checks.ListKnownAsync([.. found.Select(one => one.Reference)], token);

            foreach (var one in found.Where(one => !known.Contains(one.Reference)))
            {
                checks.Add(new Difference(new DifferenceId(identifiers.Next()), day, one, clock.GetUtcNow()));
            }

            checks.Add(new CheckedDay(day, payments, found.Count, clock.GetUtcNow()));
            return Result.Success(Unit.Value);
        },
        keepChangesOnFailure: false,
        cancellationToken);

    private Task<Result<Unit>> LookAtMoneyAsync(CancellationToken cancellationToken) => work.ExecuteAsync(
        async token =>
        {
            await checks.LockAsync(token);
            var stand = await checks.ReadStandAsync(token);
            var isLow = (await checks.ReadSituationAsync(token)).IsLow;

            if (stand.Change(isLow, clock.GetUtcNow()))
            {
                await publisher.PublishAsync(new CompanyMoneyLow(isLow, stand.ChangedAt), LowKey);
            }

            return Result.Success(Unit.Value);
        },
        keepChangesOnFailure: false,
        cancellationToken);
}

public sealed record DayRow(DateOnly Day, int Payments, int Differences, DateTimeOffset CheckedAt);

public sealed record DifferenceRow(
    Guid Id, DateOnly Day, DifferenceKind Kind, string Reference, long BookPaisa, long OtherPaisa, DateTimeOffset FoundAt);

public sealed record CheckRoom(
    MoneySituation Money, bool IsLow, IReadOnlyList<DayRow> Days, IReadOnlyList<DifferenceRow> Open);

public sealed class CheckDesk(ICheckStore checks)
{
    private const int ShownDays = 30;
    private const int ShownDifferences = 200;

    public async Task<CheckRoom> ShowAsync(CancellationToken cancellationToken)
    {
        var money = await checks.ReadSituationAsync(cancellationToken);
        return new CheckRoom(
            money,
            money.IsLow,
            [.. (await checks.ListDaysAsync(ShownDays, cancellationToken))
                .Select(day => new DayRow(day.Day, day.Payments, day.Differences, day.CheckedAt))],
            [.. (await checks.ListOpenAsync(ShownDifferences, cancellationToken)).Select(one => new DifferenceRow(
                one.Id.Value, one.Day, one.Kind, one.Reference, one.BookPaisa, one.OtherPaisa, one.FoundAt))]);
    }
}
