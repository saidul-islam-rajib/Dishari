using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Messaging.Changes;

public static class ChangeRegistration
{
    public static void AddChanges<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddValidated<ChangeOptions>(builder.Configuration, ChangeOptions.Section);
        builder.Services.AddSingleton(new SignalDatabase(builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection)));
        builder.Services.AddSingleton<ChangeFeed>();
        builder.Services.AddSingleton<IChangeFeed>(services => services.GetRequiredService<ChangeFeed>());
        builder.Services.AddScoped<IChangeSignals, DatabaseSignals<TContext>>();
        builder.Services.AddScoped<IRequestHandler<FollowChanges, ChangeStream>, FollowChangesHandler>();
        builder.Services.AddHostedService<SignalListener>();
    }
}
