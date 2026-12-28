using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Messaging;
using Platform.Persistence;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Accounts.Tests.Running;

public sealed class HolesContext(DbContextOptions<HolesContext> options)
    : ServiceContext(options, typeof(HolesContext).Assembly, typeof(HolesContext).Assembly)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings();
        base.OnModelCreating(modelBuilder);
    }
}

public sealed class HolesService : IAsyncDisposable
{
    public const string WarningDistance = "holes.warning_metres";
    public const string WarningsOn = "holes.warnings_on";

    private readonly IHost _host;

    private HolesService(IHost host) => _host = host;

    public static async Task<string> CreateDatabaseAsync(Containers containers, CancellationToken cancellationToken)
    {
        var database = containers.NewDatabase();
        await using var context = new HolesContext(
            new DbContextOptionsBuilder<HolesContext>().UseNpgsql(database).Options);
        await context.Database.EnsureCreatedAsync(cancellationToken);
        return database;
    }

    public static async Task<HolesService> StartAsync(
        Containers containers,
        string database,
        string service,
        CancellationToken cancellationToken)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:database"] = database,
            ["ConnectionStrings:kafka"] = containers.Kafka,
            ["Messaging:Service"] = service,
            ["Messaging:Schema"] = "messaging",
            ["Messaging:Partitions"] = "6",
            ["Messaging:ReplicationFactor"] = "1",
            ["Messaging:RetryDelays:0"] = "00:00:00.050",
            ["Messaging:KeepHandledFor"] = "00:05:00",
            ["Messaging:SingleCopy"] = "true",
            ["Settings:RefreshAfter"] = "00:00:00",
        });
        builder.Services.AddDbContextWithWolverineIntegration<HolesContext>(options => options.UseNpgsql(database));
        builder.AddMessaging<HolesContext>([typeof(SettingsDeclared).Assembly], [typeof(SettingValueConsumer).Assembly]);
        builder.AddSettings<HolesContext>(typeof(HolesService).Assembly);
        var host = builder.Build();
        await host.StartAsync(cancellationToken);
        return new HolesService(host);
    }

    public Task<SettingValues> ReadAsync(CancellationToken cancellationToken) =>
        _host.Services.GetRequiredService<ISettings>().ReadAsync(cancellationToken);

    public async Task KeepAsync(SettingValueChanged change, CancellationToken cancellationToken)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IKnownSettings>().KeepAsync(change, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
