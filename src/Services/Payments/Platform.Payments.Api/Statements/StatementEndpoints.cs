using Platform.Application;
using Platform.Payments.Application.Statements;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Statements;

internal static class StatementEndpoints
{
    public static void MapStatements(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadEarnings, EarningsReport>("/earnings");
        endpoints.MapQuery<ListEarnedOrders, Page<EarnedOrder>>("/earnings/orders");
        endpoints.MapQuery<ReadStatement, Statement>("/statement");
        endpoints.MapQuery<ListReceipts, Page<Receipt>>("/receipts");
        endpoints.MapQuery<ListPayments, Page<PaymentRow>>("/admin/payments");
        endpoints.MapQuery<ReadReceipt, Receipt>("/receipts/{kind}/{orderId:guid}");
    }
}
