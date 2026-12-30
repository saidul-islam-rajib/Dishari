using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Checks;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Debts;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Application.Statements;
using Platform.Payments.Application.Transfers;

namespace Platform.Payments.Application;

public static class PaymentsApplication
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(PaymentsApplication).Assembly)
            .AddScoped<MoneyBook>()
            .AddScoped<TransferDesk>()
            .AddScoped<TransferRound>()
            .AddScoped<CompanyDesk>()
            .AddScoped<RefundDesk>()
            .AddScoped<RefundTaker>()
            .AddScoped<ChargeDesk>()
            .AddScoped<ChargeAsker>()
            .AddScoped<ChargeOpener>()
            .AddSingleton<References>()
            .AddSingleton<BankListReader>()
            .AddScoped<BankDesk>()
            .AddScoped<CardDesk>()
            .AddScoped<CardRound>()
            .AddScoped<OrderDesk>()
            .AddScoped<FineDesk>()
            .AddScoped<RewardDesk>()
            .AddScoped<DebtDesk>()
            .AddScoped<DebtRound>()
            .AddScoped<PlaceDesk>()
            .AddScoped<PayoutDesk>()
            .AddScoped<PayoutRound>()
            .AddScoped<PayoutTaker>()
            .AddScoped<OwnMoneyRoom>()
            .AddScoped<SettlementDesk>()
            .AddScoped<DailyCheck>()
            .AddScoped<CheckDesk>()
            .AddScoped<LeavingDesk>()
            .AddScoped<LeavingRound>()
            .AddScoped<StatementDesk>()
            .AddScoped<ReceiptDesk>()
            .AddScoped<OpenWays>()
            .AddScoped<OwnChargeRoom>();
}
