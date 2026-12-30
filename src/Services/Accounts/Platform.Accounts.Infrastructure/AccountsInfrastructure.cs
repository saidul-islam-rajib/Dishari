using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Application.Audit;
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
using Platform.Accounts.Contracts;
using Platform.Accounts.Infrastructure.Access;
using Platform.Accounts.Infrastructure.Accounts;
using Platform.Accounts.Infrastructure.Ages;
using Platform.Accounts.Infrastructure.Agreements;
using Platform.Accounts.Infrastructure.Audit;
using Platform.Accounts.Infrastructure.Codes;
using Platform.Accounts.Infrastructure.Memberships;
using Platform.Accounts.Infrastructure.Messages;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Infrastructure.PersonalParts;
using Platform.Accounts.Infrastructure.Phones;
using Platform.Accounts.Infrastructure.QuickKeys;
using Platform.Accounts.Infrastructure.Recoveries;
using Platform.Accounts.Infrastructure.RideNumbers;
using Platform.Accounts.Infrastructure.Roles;
using Platform.Accounts.Infrastructure.SecondLocks;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Infrastructure.Settings;
using Platform.Accounts.Infrastructure.Staff;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Contacts;
using Platform.Evidence.Contracts;
using Platform.Identity.Contracts;
using Platform.Messages;
using Platform.Messaging;
using Platform.Persistence;
using Platform.Rides.Contracts;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Accounts.Infrastructure;

public static class AccountsInfrastructure
{
    public static IHostApplicationBuilder AddAccounts(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddAccountsApplication();
        builder.Services.AddDbContextWithWolverineIntegration<AccountsContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<AccountsContext>();
        builder.Services.AddScoped<IAuditTrail, AuditTrail>();
        builder.Services.AddScoped<IAuditReader, AuditTrail>();
        builder.Services.AddScoped<IPhoneStore, PhoneStore>();
        builder.Services.AddScoped<IAccountStore, AccountStore>();
        builder.Services.AddScoped<ICodeStore, CodeStore>();
        builder.Services.AddScoped<ICodeLanguages, CodeStore>();
        builder.Services.AddScoped<ISentMessages, SentMessages>();
        builder.Services.AddScoped<IRecoveryStore, RecoveryStore>();
        builder.Services.AddScoped<ISecondLockStore, SecondLockStore>();
        builder.Services.AddScoped<IQuickKeyStore, QuickKeyStore>();
        builder.Services.AddSingleton<IPhoneNumberReader, PhoneNumberReader>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.Services.AddScoped<ISettingStore, SettingStore>();
        builder.Services.AddScoped<ISettingSource, SettingStore>();
        builder.Services.AddSingleton<SettingIntake>();
        builder.AddCurrentSettings(typeof(AccountsInfrastructure).Assembly);
        builder.Services.AddScoped<IRoleStore, RoleStore>();
        builder.Services.AddScoped<ISessionStore, SessionStore>();
        builder.Services.AddScoped<IOpenSessions, SessionStore>();
        builder.Services.AddScoped<PermissionCatalog>();
        builder.Services.AddScoped<IPermissionCatalog, PermissionCatalog>();
        builder.Services.AddSingleton<RightsIntake>();
        builder.Services.AddScoped<RightsAnnouncer>();
        builder.Services.AddScoped<IBeforeCommit, RightsAnnouncer>();
        builder.Services.AddScoped<IBeforeCommit, BlockedContactWatch>();
        builder.Services.AddScoped<IAnswerStore, AnswerStore>();
        builder.Services.AddSingleton<IAgreements, AgreementFiles>();
        builder.Services.AddScoped<IMembershipStore, MembershipStore>();
        builder.Services.AddSingleton<IUserTypes, UserTypeFile>();
        builder.Services.AddScoped<IRideMeetings, RideMeetingStore>();
        builder.Services.AddScoped<ICleaner, RideMeetingCleaner>();
        builder.Services.AddPersonalParts();
        builder.AddAges();
        builder.AddStaff();
        builder.AddTokens();
        builder.AddMessages();
        builder.AddMessaging<AccountsContext>(
            [typeof(AccountsContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(StaffRightsChanged).Assembly, typeof(EvidenceContracts).Assembly, typeof(IdentityContracts).Assembly, typeof(RidesContracts).Assembly],
            [typeof(AccountsInfrastructure).Assembly]);
        builder.Services.AddHostedService<OwnSettings>();
        return builder;
    }
}
