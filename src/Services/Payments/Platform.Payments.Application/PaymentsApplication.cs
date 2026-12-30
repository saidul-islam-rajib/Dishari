using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Refunds;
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
            .AddScoped<ChargeDesk>()
            .AddScoped<ChargeAsker>()
            .AddScoped<ChargeOpener>()
            .AddSingleton<References>()
            .AddSingleton<BankListReader>()
            .AddScoped<BankDesk>()
            .AddScoped<CardDesk>()
            .AddScoped<CardRound>()
            .AddScoped<OpenWays>()
            .AddScoped<OwnChargeRoom>();
}
