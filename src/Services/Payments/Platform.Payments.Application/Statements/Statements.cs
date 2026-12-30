using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Earnings;

namespace Platform.Payments.Application.Statements;

public enum StatementPart
{
    Orders,
    Rewards,
    FineShares,
    FinesCollected,
    OwnFines,
    FinesBack,
    Payouts,
    FeesPaid,
    Refunds,
    Corrections,
}

public sealed record StatementLine(StatementPart Part, long Paisa);

public sealed record OrderTotals(int Count, long PricePaisa, long FeePaisa, long TipPaisa, long CashPaisa)
{
    public long EarnedPaisa => PricePaisa - FeePaisa + TipPaisa;

    public static OrderTotals Of(IEnumerable<FinishedOrder> orders)
    {
        FinishedOrder[] all = [.. orders];
        return new OrderTotals(
            all.Length,
            all.Sum(order => order.Parts.Price),
            all.Sum(order => order.Parts.Fee),
            all.Sum(order => order.Parts.Tip),
            all.Where(order => order.IsCash).Sum(order => order.Parts.OfPayer));
    }
}

public sealed record EarningDay(DateOnly Day, OrderTotals Totals);

public sealed record EarningsReport(
    DateOnly From, DateOnly To, OrderTotals Totals, long NotReadyPaisa, IReadOnlyList<EarningDay> Days);

public sealed record Statement(
    DateOnly From,
    DateOnly To,
    long StartPaisa,
    OrderTotals Orders,
    IReadOnlyList<StatementLine> Lines,
    long EndPaisa,
    DateTimeOffset MadeAt);

public sealed record BookedSum(BookingKind Kind, string Subject, Purpose Purpose, bool IsPlus, long Paisa);

public interface IStatementStore
{
    Task<IReadOnlyList<FinishedOrder>> ListEarnedAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<IReadOnlyList<FinishedOrder>> ListBookedAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<long> SumBeforeAsync(Guid person, DateTimeOffset before, CancellationToken cancellationToken);

    Task<IReadOnlyList<BookedSum>> SumAsync(
        Guid person, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
}

public sealed class StatementDesk(IStatementStore store, LocalCalendar calendar, ICurrentUser user, TimeProvider clock)
{
    public async Task<EarningsReport> ReadEarningsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        FinishedOrder[] orders = [.. (await store.ListEarnedAsync(
            user.AccountId!.Value, calendar.StartOf(from), calendar.StartOf(to.AddDays(1)), cancellationToken))
            .Where(order => order.Check != OrderCheck.Refused)];
        return new EarningsReport(
            from,
            to,
            OrderTotals.Of(orders),
            orders.Where(order => order.BookedAt is null).Sum(order => order.Parts.OfEarner),
            [.. orders.GroupBy(order => calendar.DayOf(order.FinishedAt))
                .OrderByDescending(day => day.Key)
                .Select(day => new EarningDay(day.Key, OrderTotals.Of(day)))]);
    }

    public async Task<Statement> ReadStatementAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var person = user.AccountId!.Value;
        var (start, end) = (calendar.StartOf(from), calendar.StartOf(to.AddDays(1)));
        var before = await store.SumBeforeAsync(person, start, cancellationToken);
        StatementLine[] lines = [.. (await store.SumAsync(person, start, end, cancellationToken))
            .GroupBy(PartOf, sum => sum.Paisa)
            .Select(part => new StatementLine(part.Key, part.Sum()))
            .Where(line => line.Paisa != 0)
            .OrderBy(line => line.Part)];
        return new Statement(
            from,
            to,
            before,
            OrderTotals.Of(await store.ListBookedAsync(person, start, end, cancellationToken)),
            lines,
            before + lines.Sum(line => line.Paisa),
            clock.GetUtcNow());
    }

    private static StatementPart PartOf(BookedSum sum) => (sum.Kind, sum.Subject) switch
    {
        (BookingKind.Earned, _) => StatementPart.Orders,
        (BookingKind.Rewarded, _) => StatementPart.Rewards,
        (BookingKind.FineTaken, _) when sum.Purpose == Purpose.OwedByPerson => StatementPart.FinesCollected,
        (BookingKind.FineTaken, _) => sum.IsPlus ? StatementPart.FineShares : StatementPart.OwnFines,
        (BookingKind.Undone, FineDesk.Subject) => StatementPart.FinesBack,
        (BookingKind.Promised, _) or (BookingKind.Undone, PayoutDesk.Subject) => StatementPart.Payouts,
        (BookingKind.Paid, _) => StatementPart.FeesPaid,
        (BookingKind.PaidBack, _) => StatementPart.Refunds,
        _ => StatementPart.Corrections,
    };
}

public interface IPeriod
{
    DateOnly From { get; }

    DateOnly To { get; }
}

public abstract class PeriodValidator<T> : AbstractValidator<T>
    where T : IPeriod
{
    private const int DaysOfALongYear = 366;

    protected PeriodValidator()
    {
        RuleFor(request => request.From).GreaterThan(DateOnly.MinValue).WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.To)
            .Must((request, to) => to < DateOnly.MaxValue && to.DayNumber - request.From.DayNumber is >= 0 and < DaysOfALongYear)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed record ReadEarnings(DateOnly From, DateOnly To) : IQuery<EarningsReport>, IPeriod
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadEarningsValidator : PeriodValidator<ReadEarnings>;

public sealed class ReadEarningsHandler(StatementDesk desk) : IRequestHandler<ReadEarnings, EarningsReport>
{
    public async Task<Result<EarningsReport>> HandleAsync(ReadEarnings request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await desk.ReadEarningsAsync(request.From, request.To, cancellationToken);
    }
}

public sealed record ReadStatement(DateOnly From, DateOnly To) : IQuery<Statement>, IPeriod
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadStatementValidator : PeriodValidator<ReadStatement>;

public sealed class ReadStatementHandler(StatementDesk desk) : IRequestHandler<ReadStatement, Statement>
{
    public async Task<Result<Statement>> HandleAsync(ReadStatement request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await desk.ReadStatementAsync(request.From, request.To, cancellationToken);
    }
}
