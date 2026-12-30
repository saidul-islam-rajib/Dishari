using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Earnings;

namespace Platform.Payments.Application.Statements;

public enum EarnedState
{
    Ready,
    WaitsForMoney,
    BeingChecked,
    NotReal,
    PaidOut,
}

public sealed record EarnedOrder(
    string Kind,
    Guid OrderId,
    DateTimeOffset FinishedAt,
    bool IsCash,
    long PricePaisa,
    long FeePaisa,
    long TipPaisa,
    long EarnedPaisa,
    long CashPaisa,
    EarnedState State)
{
    public static EarnedOrder From(FinishedOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new EarnedOrder(
            order.Kind,
            order.OrderId,
            order.FinishedAt,
            order.IsCash,
            order.Parts.Price,
            order.Parts.Fee,
            order.Parts.Tip,
            order.Parts.OfEarner,
            order.IsCash ? order.Parts.OfPayer + order.FinesPaisa : 0,
            order switch
            {
                { Check: OrderCheck.Refused } => EarnedState.NotReal,
                { Check: OrderCheck.Waiting } => EarnedState.BeingChecked,
                { BookedAt: null } => EarnedState.WaitsForMoney,
                { PayoutId: not null } => EarnedState.PaidOut,
                _ => EarnedState.Ready,
            });
    }
}

public sealed record PaidOrder(Charge Charge, long BackPaisa);

public sealed record Receipt(
    string Kind,
    Guid OrderId,
    DateTimeOffset At,
    bool IsCash,
    string? Way,
    long? PricePaisa,
    long DiscountPaisa,
    long FineCreditPaisa,
    long TipPaisa,
    long FinesPaisa,
    long PaidPaisa,
    long BackPaisa);

public interface IReceiptStore
{
    Task<IReadOnlyList<FinishedOrder>> ListOrdersAsync(
        Guid earnerId, DateTimeOffset from, DateTimeOffset to, Guid? after, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<FinishedOrder>> ListPaidOrdersAsync(
        Guid payerId, DateTimeOffset before, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaidOrder>> ListPaidChargesAsync(
        Guid payerId, DateTimeOffset before, int size, CancellationToken cancellationToken);

    Task<FinishedOrder?> FindOrderAsync(string kind, Guid orderId, CancellationToken cancellationToken);

    Task<PaidOrder?> FindPaidAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken);

    Task<long> SumToPlaceAsync(string kind, Guid orderId, Guid personId, CancellationToken cancellationToken);
}

public sealed class ReceiptDesk(IReceiptStore store, ICurrentUser user)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<IReadOnlyList<Receipt>> ListAsync(DateTimeOffset before, int size, CancellationToken cancellationToken)
    {
        var orders = await store.ListPaidOrdersAsync(AccountId, before, size, cancellationToken);
        var charges = await store.ListPaidChargesAsync(AccountId, before, size, cancellationToken);
        List<Receipt> receipts = [.. charges.Select(paid => Make(paid))];

        foreach (var order in orders)
        {
            receipts.Add(await MakeAsync(order, cancellationToken));
        }

        return [.. receipts.OrderByDescending(receipt => receipt.At).Take(size)];
    }

    public async Task<Receipt?> FindAsync(string kind, Guid orderId, CancellationToken cancellationToken) =>
        await store.FindOrderAsync(kind, orderId, cancellationToken) is { } order && order.PayerId == AccountId
            ? await MakeAsync(order, cancellationToken)
            : await store.FindPaidAsync(kind, orderId, AccountId, cancellationToken) is { } paid ? Make(paid) : null;

    private static Receipt Make(PaidOrder paid) => new(
        paid.Charge.Kind,
        paid.Charge.OrderId,
        paid.Charge.EndedAt!.Value,
        IsCash: false,
        paid.Charge.Way,
        PricePaisa: null,
        0,
        0,
        0,
        0,
        paid.Charge.Paisa,
        paid.BackPaisa);

    private async Task<Receipt> MakeAsync(FinishedOrder order, CancellationToken cancellationToken)
    {
        var charge = await store.FindPaidAsync(order.Kind, order.OrderId, order.PayerId, cancellationToken);
        var toPlace = await store.SumToPlaceAsync(order.Kind, order.OrderId, order.PayerId, cancellationToken);
        var isReal = order.Check != OrderCheck.Refused;
        var cash = order.IsCash ? order.Parts.OfPayer + order.FinesPaisa : 0;
        return new Receipt(
            order.Kind,
            order.OrderId,
            order.FinishedAt,
            order.IsCash,
            charge?.Charge.Way,
            isReal ? order.Parts.Price : 0,
            isReal ? order.Parts.CompanyPart : 0,
            isReal ? order.Parts.FineCredit : 0,
            isReal ? order.Parts.Tip : 0,
            isReal ? order.FinesPaisa : 0,
            cash + (charge?.Charge.Paisa ?? 0),
            toPlace + (charge?.BackPaisa ?? 0));
    }
}

public sealed record ListEarnedOrders(DateOnly From, DateOnly To, Guid? After, int? Size) : IQuery<Page<EarnedOrder>>, IPeriod
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListEarnedOrdersValidator : PeriodValidator<ListEarnedOrders>
{
    public ListEarnedOrdersValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListEarnedOrdersHandler(IReceiptStore store, LocalCalendar calendar, ICurrentUser user)
    : IRequestHandler<ListEarnedOrders, Page<EarnedOrder>>
{
    public async Task<Result<Page<EarnedOrder>>> HandleAsync(ListEarnedOrders request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        return (await store.ListOrdersAsync(
                user.AccountId!.Value,
                calendar.StartOf(request.From),
                calendar.StartOf(request.To.AddDays(1)),
                request.After,
                size + 1,
                cancellationToken))
            .Select(EarnedOrder.From).ToPage(size);
    }
}

public sealed record ListReceipts(DateTimeOffset? Before, int? Size) : IQuery<Page<Receipt>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListReceiptsValidator : AbstractValidator<ListReceipts>
{
    public ListReceiptsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListReceiptsHandler(ReceiptDesk desk, TimeProvider clock) : IRequestHandler<ListReceipts, Page<Receipt>>
{
    public async Task<Result<Page<Receipt>>> HandleAsync(ListReceipts request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var before = request.Before?.ToUniversalTime() ?? clock.GetUtcNow().AddDays(1);
        return (await desk.ListAsync(before, size + 1, cancellationToken)).ToPage(size);
    }
}

public sealed record ReadReceipt(string Kind, Guid OrderId) : IQuery<Receipt>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadReceiptHandler(ReceiptDesk desk) : IRequestHandler<ReadReceipt, Receipt>
{
    public async Task<Result<Receipt>> HandleAsync(ReadReceipt request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await desk.FindAsync(request.Kind, request.OrderId, cancellationToken) is { } receipt
            ? receipt
            : new Error(ReceiptErrorCodes.Unknown, ErrorKind.NotFound);
    }
}

public static class ReceiptErrorCodes
{
    public const string Unknown = "receipts.unknown";
}
