using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.Payments.Application;

public static class PaymentsApplication
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(PaymentsApplication).Assembly);
}
