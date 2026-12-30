using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Application;
using Platform.Messaging;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Support.Application;
using Platform.Support.Application.Access;
using Platform.Support.Application.Numbers;
using Platform.Support.Contracts;
using Platform.Support.Infrastructure.Numbers;
using Platform.Support.Infrastructure.Persistence;
using Wolverine.EntityFrameworkCore;

namespace Platform.Support.Infrastructure;

public static class SupportInfrastructure
{
    public static IHostApplicationBuilder AddSupport(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddSupportApplication();
        builder.Services.AddDbContextWithWolverineIntegration<SupportContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<SupportContext>();
        builder.AddMessaging<SupportContext>(
            [typeof(SupportContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly],
            [typeof(SupportInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddScoped<INumberStore, NumberStore>();
        builder.AddSettings<SupportContext>(typeof(SupportInfrastructure).Assembly);
        builder.AddAccess<SupportContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
