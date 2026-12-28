using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Application.Settings;
using Platform.Application;

namespace Platform.Accounts.Application;

public static class AccountsApplication
{
    public static IServiceCollection AddAccountsApplication(this IServiceCollection services)
    {
        services.AddUseCases(typeof(AccountsApplication).Assembly);
        services.AddScoped<ChangeStamps>();
        services.AddScoped<SettingDefiner>();
        services.AddScoped<PhoneGuard>();
        services.AddScoped<CodeRequestFinder>();
        services.AddScoped<CodeCheck>();
        services.AddScoped<CodeDelivery>();
        services.AddScoped<RecoveryNotice>();
        services.AddScoped<SessionKeeper>();
        return services;
    }
}
