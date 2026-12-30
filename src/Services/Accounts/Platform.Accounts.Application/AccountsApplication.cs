using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Memberships;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Application.RideNumbers;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Application.Staff;
using Platform.Application;

namespace Platform.Accounts.Application;

public static class AccountsApplication
{
    public static IServiceCollection AddAccountsApplication(this IServiceCollection services)
    {
        services.AddUseCases(typeof(AccountsApplication).Assembly);
        services.AddScoped<ChangeStamps>();
        services.AddScoped<SettingDefiner>();
        services.AddScoped<SettingGuard>();
        services.AddSingleton<ISettingRule, SignUpRule>();
        services.AddScoped<PhoneGuard>();
        services.AddScoped<CodeRequestFinder>();
        services.AddSingleton<CodeMeter>();
        services.AddScoped<CodeAllowance>();
        services.AddScoped<CodeCheck>();
        services.AddScoped<SecondLockCheck>();
        services.AddScoped<QuickKeyFinder>();
        services.AddScoped<MessageDelivery>();
        services.AddScoped<CodeDelivery>();
        services.AddScoped<RecoveryNotice>();
        services.AddScoped<SessionKeeper>();
        services.AddScoped<RoleAccess>();
        services.AddScoped<StaffAccounts>();
        services.AddScoped<StaffInviter>();
        services.AddScoped<StaffFinder>();
        services.AddScoped<InvitationFinder>();
        services.AddScoped<AgreementCheck>();
        services.AddScoped<GuardianNumbers>();
        services.AddScoped<OpenTypes>();
        services.AddScoped<FollowedMemberships>();
        services.AddScoped<OwnTypeReader>();
        services.AddScoped<RoleDetails>();
        services.AddScoped<RoleFinder>();
        services.AddScoped<RideMeetingNews>();
        services.AddScoped<IPermissionChecker, RoleAccess>();
        return services;
    }
}
