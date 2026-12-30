using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Company;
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
            .AddScoped<CompanyDesk>();
}
