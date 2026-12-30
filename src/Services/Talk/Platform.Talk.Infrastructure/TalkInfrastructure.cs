using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messaging;
using Platform.Messaging.Changes;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Talk.Application;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Calls;
using Platform.Talk.Application.Chats;
using Platform.Talk.Contracts;
using Platform.Talk.Infrastructure.Calls;
using Platform.Talk.Infrastructure.Chats;
using Platform.Talk.Infrastructure.OwnParts;
using Platform.Talk.Infrastructure.Persistence;
using Wolverine.EntityFrameworkCore;

namespace Platform.Talk.Infrastructure;

public static class TalkInfrastructure
{
    public static IHostApplicationBuilder AddTalk(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddTalkApplication();
        builder.Services.AddDbContextWithWolverineIntegration<TalkContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<TalkContext>();
        builder.AddMessaging<TalkContext>(
            [typeof(TalkContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(TripAccepted).Assembly],
            [typeof(TalkInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddOwnParts<TalkParts>();
        builder.Services.AddScoped<IChatStore, ChatStore>();
        builder.Services.AddScoped<ICallStore, CallStore>();
        var calls = builder.Services.AddValidated<CallOptions>(builder.Configuration, CallOptions.Section);

        if (calls.Pretend && builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Pretend calls can't be used in production.");
        }

        if (calls.Pretend)
        {
            builder.Services.AddSingleton<ICallCompany, PretendCallCompany>();
        }
        else
        {
            builder.Services.AddSingleton<ICallCompany, NoCallCompany>();
        }

        builder.Services.AddHostedService<CallWatch>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.AddChanges<TalkContext>();
        builder.AddSettings<TalkContext>(typeof(TalkInfrastructure).Assembly);
        builder.AddAccess<TalkContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
