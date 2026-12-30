using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Platform.Persistence;

public static class PersistenceRegistration
{
    private const string HealthCheckName = "database";
    private const string HistoryTable = "schema_changes";

    public static IServiceCollection AddDatabaseUpkeep<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddHostedService<DatabaseMigrator<TContext>>();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck<TContext>>(HealthCheckName);
        return services;
    }

    public static IServiceCollection AddRepeatedWork<TWork>(this IServiceCollection services)
        where TWork : RepeatedWork
    {
        services.AddSingleton<TWork>();
        return services.AddHostedService(provider => provider.GetRequiredService<TWork>());
    }

    public static DbContextOptionsBuilder UseServiceDatabase(this DbContextOptionsBuilder options, string connection)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable(HistoryTable));
    }
}
