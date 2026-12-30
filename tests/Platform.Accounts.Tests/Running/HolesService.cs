using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Domain;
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
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}

public sealed class HolesService : IAsyncDisposable
{
    public const string WarningDistance = "holes.warning_metres";
    public const string ViewHoles = "holes.view";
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
        string kafka,
        string database,
        string service,
        CancellationToken cancellationToken)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:database"] = database,
            ["ConnectionStrings:kafka"] = kafka,
            ["Messaging:Service"] = service,
            ["Messaging:Schema"] = "messaging",
            ["Messaging:Partitions"] = "6",
            ["Messaging:ReplicationFactor"] = "1",
            ["Messaging:RetryDelays:0"] = "00:00:00.050",
            ["Messaging:KeepHandledFor"] = "00:05:00",
            ["Messaging:SingleCopy"] = "true",
            ["Settings:RefreshAfter"] = "00:00:00",
            ["Settings:Connections"] = "2",
            ["Access:KeepEndedSessions"] = "1.00:00:00",
        });
        builder.Services.AddDbContextWithWolverineIntegration<HolesContext>(options => options.UseNpgsql(database));
        builder.AddMessaging<HolesContext>(
            [typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly],
            [typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.AddSettings<HolesContext>(typeof(HolesService).Assembly);
        builder.AddAccess<HolesContext>([ViewHoles]);
        var host = builder.Build();
        await host.StartAsync(cancellationToken);
        return new HolesService(host);
    }

    public Task<SettingValues> ReadAsync(CancellationToken cancellationToken) =>
        _host.Services.GetRequiredService<ISettings>().ReadAsync(cancellationToken);

    public async Task<bool> AllowsAsync(Guid account, string permission, CancellationToken cancellationToken)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPermissionChecker>()
            .IsAllowedAsync(account, permission, cancellationToken);
    }

    public async Task RecordAsync(AuditRecord record, bool separately, CancellationToken cancellationToken)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var trail = scope.ServiceProvider.GetRequiredService<IAuditTrail>();

        if (separately)
        {
            await trail.AddSeparatelyAsync(record, cancellationToken);
            return;
        }

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await trail.AddAsync(record, token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    public async Task<bool> IsOpenAsync(Guid session, CancellationToken cancellationToken)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOpenSessions>().IsOpenAsync(session, cancellationToken);
    }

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
