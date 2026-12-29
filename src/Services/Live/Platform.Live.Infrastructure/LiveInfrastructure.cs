using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Application;
using Platform.Live.Application;
using Platform.Live.Application.Access;
using Platform.Live.Contracts;
using Platform.Live.Infrastructure.Persistence;
using Platform.Messaging;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Live.Infrastructure;

public static class LiveInfrastructure
{
    public static IHostApplicationBuilder AddLive(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddLiveApplication();
        builder.Services.AddDbContextWithWolverineIntegration<LiveContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<LiveContext>();
        builder.AddMessaging<LiveContext>(
            [typeof(LiveContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly],
            [typeof(LiveInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.AddSettings<LiveContext>(typeof(LiveInfrastructure).Assembly);
        builder.AddAccess<LiveContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
