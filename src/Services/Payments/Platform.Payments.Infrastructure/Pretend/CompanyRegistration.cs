using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Payments.Application.Transfers;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Payments.Infrastructure.Pretend;

internal static class CompanyRegistration
{
    public static void AddPaymentCompany(this IHostApplicationBuilder builder)
    {
        var options = builder.Services.AddValidated<CompanyOptions>(builder.Configuration, CompanyOptions.Section);

        if (!options.Pretend)
        {
            builder.Services.AddSingleton<IPaymentCompany, NoPaymentCompany>();
            return;
        }

        if (builder.Environment.IsProduction() || options.PretendPage is null)
        {
            throw new InvalidOperationException("Pretend money needs its page, and can't be used in production.");
        }

        builder.Services.AddSingleton<PretendCompany>();
        builder.Services.AddSingleton<IPaymentCompany>(services => services.GetRequiredService<PretendCompany>());
        builder.Services.AddSingleton<IPretendCompany>(services => services.GetRequiredService<PretendCompany>());
    }
}
