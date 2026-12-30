using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Statements;

public sealed record PaymentRow(
    string Kind,
    Guid OrderId,
    Guid PersonId,
    long Paisa,
    long BackPaisa,
    bool IsCash,
    string? Way,
    ChargeState State,
    DateTimeOffset At) : IPersonRecord;

public sealed record PaymentFilter(Guid? OrderId, Guid? PersonId, ChargeState? State, DateTimeOffset Before);

public interface IPaymentRows
{
    Task<IReadOnlyList<PaymentRow>> ListAsync(PaymentFilter filter, int size, CancellationToken cancellationToken);
}

public sealed record ListPayments(Guid? OrderId, Guid? PersonId, ChargeState? State, DateTimeOffset? Before, int? Size)
    : IQuery<Page<PaymentRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ListPaymentsValidator : AbstractValidator<ListPayments>
{
    public ListPaymentsValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class ListPaymentsHandler(IPaymentRows rows, TimeProvider clock) : IRequestHandler<ListPayments, Page<PaymentRow>>
{
    public async Task<Result<Page<PaymentRow>>> HandleAsync(ListPayments request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var before = request.Before?.ToUniversalTime() ?? clock.GetUtcNow().AddDays(1);
        return (await rows.ListAsync(
            new PaymentFilter(request.OrderId, request.PersonId, request.State, before), size + 1, cancellationToken)).ToPage(size);
    }
}
