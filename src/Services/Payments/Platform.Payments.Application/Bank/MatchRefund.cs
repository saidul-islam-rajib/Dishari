using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Refunds;

namespace Platform.Payments.Application.Bank;

public sealed record MatchRefund(Guid Id, Guid RefundId) : ICommand<BankLineRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageBankList);

    public AuditSubject Audit => new("bank_list.match_refund", RefundId.ToString(), null) { NeedsReason = false };
}

public sealed class MatchRefundHandler(BankDesk bank, IRefundStore refunds, RefundDesk desk, TimeProvider clock)
    : IRequestHandler<MatchRefund, BankLineRow>
{
    public async Task<Result<BankLineRow>> HandleAsync(MatchRefund request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var line = await bank.TakeAsync(request.Id, cancellationToken);

        if (!line.Succeeded)
        {
            return Result.Failure<BankLineRow>(line.Errors);
        }

        if (await refunds.FindAsync(request.RefundId, cancellationToken) is not { } refund)
        {
            return new Error(RefundErrorCodes.Unknown, ErrorKind.NotFound);
        }

        if (refund is not { Route: RefundRoute.ByHand, State: RefundState.Sending })
        {
            return new Error(RefundErrorCodes.NotByHand, ErrorKind.Conflict);
        }

        if (line.Value.Paisa != -refund.Paisa)
        {
            return new Error(BankErrorCodes.OtherAmount, ErrorKind.Conflict);
        }

        var used = line.Value.Use(refund.Id.Value, bank.MemberId, clock.GetUtcNow());

        if (!used.Succeeded)
        {
            return Result.Failure<BankLineRow>(used.Errors);
        }

        await desk.EndAsync(refund, isSent: true, cancellationToken);
        return BankLineRow.From(line.Value);
    }
}
