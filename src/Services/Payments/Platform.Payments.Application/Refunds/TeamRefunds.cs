using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;

namespace Platform.Payments.Application.Refunds;

public sealed record RefundRow(
    Guid Id,
    string Kind,
    Guid OrderId,
    Guid PersonId,
    long Paisa,
    RefundCause Cause,
    RefundRoute Route,
    RefundState State,
    string? Reason,
    Guid? AskedBy,
    DateTimeOffset MadeAt,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateTimeOffset? EndedAt) : IPersonRecord
{
    public static RefundRow From(Refund refund)
    {
        ArgumentNullException.ThrowIfNull(refund);
        return new RefundRow(
            refund.Id.Value,
            refund.Kind,
            refund.OrderId,
            refund.PersonId,
            refund.Paisa,
            refund.Cause,
            refund.Route,
            refund.State,
            refund.Reason,
            refund.AskedBy,
            refund.MadeAt,
            refund.DecidedBy,
            refund.DecidedAt,
            refund.EndedAt);
    }
}

public sealed class RefundTaker(
    IChargeStore charges, IEarningStore orders, IRefundStore refunds, ChargeDesk chargeDesk, RefundDesk desk, ICurrentUser user)
{
    public Guid MemberId => user.AccountId!.Value;

    public async Task<Result<Refund>> MakeAsync(AskRefund wish, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(wish);
        var order = await orders.TakeAsync(wish.Kind!, wish.OrderId, cancellationToken);
        var paid = (await charges.ListPaidAsync(wish.Kind!, wish.OrderId, cancellationToken))
            .SingleOrDefault(charge => charge.Charge.PayerId == wish.PersonId);

        if (paid is { Left: > 0 })
        {
            return paid.Left < wish.Paisa
                ? new Error(RefundErrorCodes.TooMuch, ErrorKind.Conflict, "paisa")
                : desk.Make(
                    new RefundOf(wish.Kind!, wish.OrderId, wish.PersonId, paid.Charge.Id.Value, paid.Charge.PaidBy),
                    wish.Paisa,
                    RefundCause.Decided,
                    FromOf(paid.Charge, order?.BookedAt),
                    RefundDesk.RouteOf((await charges.FindTryAsync(new ChargeTryId(paid.Charge.PaidBy!.Value), cancellationToken))!));
        }

        if (order is not { IsCash: true, BookedAt: not null } || order.PayerId != wish.PersonId)
        {
            return new Error(RefundErrorCodes.NothingPaid, ErrorKind.Conflict);
        }

        var left = order.Parts.OfPayer + order.FinesPaisa
            - await refunds.SumToPlaceAsync(wish.Kind!, wish.OrderId, cancellationToken);
        return left < wish.Paisa
            ? new Error(RefundErrorCodes.TooMuch, ErrorKind.Conflict, "paisa")
            : desk.Make(
                new RefundOf(wish.Kind!, wish.OrderId, wish.PersonId, ChargeId: null, TryId: null),
                wish.Paisa,
                RefundCause.Decided,
                Purpose.Goodwill,
                RefundRoute.Place);
    }

    public async Task<Result<Refund>> TakeAsync(Guid id, CancellationToken cancellationToken) =>
        await refunds.FindAsync(id, cancellationToken) is { } refund
            ? refund
            : new Error(RefundErrorCodes.Unknown, ErrorKind.NotFound);

    public async Task<Purpose> ReadPurposeAsync(Refund refund, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(refund);
        var order = await orders.TakeAsync(refund.Kind, refund.OrderId, cancellationToken);
        return refund.ChargeId is { } id && await charges.TakeAsync(new ChargeId(id), cancellationToken) is { } charge
            ? FromOf(charge, order?.BookedAt)
            : Purpose.Goodwill;
    }

    public async Task StartAsync(Refund refund, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(refund);
        var paid = refund.TryId is { } id ? await charges.FindTryAsync(new ChargeTryId(id), cancellationToken) : null;
        await desk.StartAsync(refund, paid, cancellationToken);
    }

    private Purpose FromOf(Charge charge, DateTimeOffset? bookedAt)
    {
        var purpose = chargeDesk.PurposeOf(charge);
        return purpose == Purpose.Orders && bookedAt is not null ? Purpose.Goodwill : purpose;
    }
}

public sealed record AskRefund(string? Kind, Guid OrderId, Guid PersonId, long Paisa, string? Reason)
    : ICommand<RefundRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.GiveRefunds);

    public AuditSubject Audit => new("refund.ask", OrderId.ToString(), Reason);
}

public sealed class AskRefundValidator : AbstractValidator<AskRefund>
{
    public AskRefundValidator()
    {
        RuleFor(request => request.Kind).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Paisa).InclusiveBetween(1, Booking.Most).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class AskRefundHandler(RefundTaker taker, ISettings settings) : IRequestHandler<AskRefund, RefundRow>
{
    public async Task<Result<RefundRow>> HandleAsync(AskRefund request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.PersonId == taker.MemberId)
        {
            return new Error(RefundErrorCodes.SecondPersonNeeded, ErrorKind.Forbidden);
        }

        var made = await taker.MakeAsync(request, cancellationToken);

        if (!made.Succeeded)
        {
            return Result.Failure<RefundRow>(made.Errors);
        }

        var limit = Money.FromTaka((await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.SecondPersonTaka));
        made.Value.AskFor(taker.MemberId, request.Reason!, request.Paisa >= limit);

        if (made.Value.State == RefundState.Sending)
        {
            await taker.StartAsync(made.Value, cancellationToken);
        }

        return RefundRow.From(made.Value);
    }
}

public sealed record ApproveRefund(Guid Id) : ICommand<RefundRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ApproveMoney);

    public AuditSubject Audit => new("refund.approve", Id.ToString(), null) { NeedsReason = false };
}

public sealed class ApproveRefundHandler(RefundTaker taker, TimeProvider clock) : IRequestHandler<ApproveRefund, RefundRow>
{
    public async Task<Result<RefundRow>> HandleAsync(ApproveRefund request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var refund = await taker.TakeAsync(request.Id, cancellationToken);

        if (!refund.Succeeded)
        {
            return Result.Failure<RefundRow>(refund.Errors);
        }

        var approved = refund.Value.Approve(
            taker.MemberId, await taker.ReadPurposeAsync(refund.Value, cancellationToken), clock.GetUtcNow());

        if (!approved.Succeeded)
        {
            return Result.Failure<RefundRow>(approved.Errors);
        }

        await taker.StartAsync(refund.Value, cancellationToken);
        return RefundRow.From(refund.Value);
    }
}

public sealed record StopRefund(Guid Id, string? Reason) : ICommand<RefundRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ApproveMoney);

    public AuditSubject Audit => new("refund.stop", Id.ToString(), Reason);
}

public sealed class StopRefundHandler(RefundTaker taker, TimeProvider clock) : IRequestHandler<StopRefund, RefundRow>
{
    public async Task<Result<RefundRow>> HandleAsync(StopRefund request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var refund = await taker.TakeAsync(request.Id, cancellationToken);
        var stopped = refund.Succeeded ? refund.Value.Stop(taker.MemberId, clock.GetUtcNow()) : refund;
        return stopped.Succeeded ? RefundRow.From(refund.Value) : Result.Failure<RefundRow>(stopped.Errors);
    }
}

public sealed record ListRefunds(RefundState? State, Guid? PersonId, Guid? OrderId, Guid? After, int? Size)
    : IQuery<Page<RefundRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ListRefundsValidator : AbstractValidator<ListRefunds>
{
    public ListRefundsValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class ListRefundsHandler(IRefundStore refunds) : IRequestHandler<ListRefunds, Page<RefundRow>>
{
    public async Task<Result<Page<RefundRow>>> HandleAsync(ListRefunds request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var filter = new RefundFilter(request.State, request.PersonId, request.OrderId, request.After);
        return (await refunds.ListAsync(filter, size + 1, cancellationToken)).Select(RefundRow.From).ToPage(size);
    }
}
