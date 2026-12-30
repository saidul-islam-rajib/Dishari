using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Book;
using Platform.Payments.Domain.Payouts;

namespace Platform.Payments.Application.Payouts;

public sealed record PayoutRow(
    Guid Id,
    Guid AccountId,
    long Paisa,
    PayoutState State,
    bool IsAsked,
    string? Way,
    string? LastDigits,
    DateTimeOffset MadeAt,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateTimeOffset? EndedAt) : IPersonRecord
{
    public static PayoutRow From(Payout payout)
    {
        ArgumentNullException.ThrowIfNull(payout);
        return new PayoutRow(
            payout.Id.Value,
            payout.AccountId,
            payout.Paisa,
            payout.State,
            payout.IsAsked,
            payout.Way,
            payout.LastDigits,
            payout.MadeAt,
            payout.DecidedBy,
            payout.DecidedAt,
            payout.EndedAt);
    }
}

public sealed record ListPayouts(PayoutState? State, Guid? AccountId, Guid? After, int? Size) : IQuery<Page<PayoutRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ListPayoutsValidator : AbstractValidator<ListPayouts>
{
    public ListPayoutsValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class ListPayoutsHandler(IPayoutStore payouts) : IRequestHandler<ListPayouts, Page<PayoutRow>>
{
    public async Task<Result<Page<PayoutRow>>> HandleAsync(ListPayouts request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var filter = new PayoutFilter(request.AccountId, request.State, request.After);
        return (await payouts.ListAsync(filter, size + 1, cancellationToken)).Select(PayoutRow.From).ToPage(size);
    }
}

public sealed class PayoutTaker(IPayoutStore payouts, MoneyBook book, ICurrentUser user)
{
    public async Task<Result<PayoutRow>> DecideAsync(
        Guid id, Func<Payout, Guid, Task<Result>> decide, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decide);

        if (await payouts.FindAsync(id, cancellationToken) is not { } payout)
        {
            return new Error(PayoutErrorCodes.Unknown, ErrorKind.NotFound);
        }

        await book.LockAsync(payout.AccountId, cancellationToken);
        var decided = await decide(payout, user.AccountId!.Value);
        return decided.Succeeded ? PayoutRow.From(payout) : Result.Failure<PayoutRow>(decided.Errors);
    }
}

public sealed record ApprovePayout(Guid Id) : ICommand<PayoutRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ApproveMoney);

    public AuditSubject Audit => new("payout.approve", Id.ToString(), null) { NeedsReason = false };
}

public sealed class ApprovePayoutHandler(PayoutTaker taker, PayoutDesk desk) : IRequestHandler<ApprovePayout, PayoutRow>
{
    public Task<Result<PayoutRow>> HandleAsync(ApprovePayout request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return taker.DecideAsync(
            request.Id, (payout, member) => desk.ApproveAsync(payout, member, cancellationToken), cancellationToken);
    }
}

public sealed record StopPayout(Guid Id, string? Reason) : ICommand<PayoutRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ApproveMoney);

    public AuditSubject Audit => new("payout.stop", Id.ToString(), Reason);
}

public sealed class StopPayoutHandler(PayoutTaker taker, PayoutDesk desk) : IRequestHandler<StopPayout, PayoutRow>
{
    public Task<Result<PayoutRow>> HandleAsync(StopPayout request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return taker.DecideAsync(
            request.Id, (payout, member) => desk.StopAsync(payout, member, cancellationToken), cancellationToken);
    }
}
