using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Platform.Application;
using Platform.Domain;
using Platform.Sample.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Messaging.Tests;

public sealed class SampleService : IAsyncDisposable
{
    private readonly IHost _host;

    private SampleService(IHost host) => _host = host;

    public HandlerLog Log => _host.Services.GetRequiredService<HandlerLog>();

    public static async Task<string> CreateDatabaseAsync(BrokerFixture broker, CancellationToken cancellationToken)
    {
        var builder = new NpgsqlConnectionStringBuilder(broker.Database.GetConnectionString())
        {
            Database = $"notes_{Guid.NewGuid():N}",
        };
        await using var context = new NotesContext(
            new DbContextOptionsBuilder<NotesContext>().UseNpgsql(builder.ConnectionString).Options);
        await context.Database.EnsureCreatedAsync(cancellationToken);
        return builder.ConnectionString;
    }

    public static async Task<SampleService> StartAsync(
        BrokerFixture broker,
        string database,
        CancellationToken cancellationToken,
        Action<IServiceCollection>? customise = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:database"] = database,
            ["ConnectionStrings:kafka"] = broker.Kafka.GetBootstrapAddress(),
            ["Messaging:Service"] = new NpgsqlConnectionStringBuilder(database).Database,
            ["Messaging:Schema"] = "messaging",
            ["Messaging:Partitions"] = "3",
            ["Messaging:ReplicationFactor"] = "1",
            ["Messaging:RetryDelays:0"] = "00:00:00.050",
            ["Messaging:RetryDelays:1"] = "00:00:00.100",
            ["Messaging:KeepHandledFor"] = "00:05:00",
            ["Messaging:SingleCopy"] = "true",
        });
        builder.Services.AddDbContextWithWolverineIntegration<NotesContext>(options => options.UseNpgsql(database));
        builder.Services.AddScoped<IDomainEventHandler<NoteWritten>, PublishWrittenNote>();
        builder.Services.AddSingleton<HandlerLog>();
        builder.AddMessaging<NotesContext>([typeof(NoteSaved).Assembly], [typeof(NoteSavedConsumer).Assembly]);

        customise?.Invoke(builder.Services);

        var host = builder.Build();
        await host.StartAsync(cancellationToken);
        return new SampleService(host);
    }

    public Task<Result<Unit>> SaveAsync(IEnumerable<Note> notes, CancellationToken cancellationToken) => ExecuteAsync(
        (context, _) =>
        {
            context.Notes.AddRange(notes);
            return Task.FromResult(Result.Success(Unit.Value));
        },
        keepChangesOnFailure: false,
        cancellationToken);

    public async Task<Result<Unit>> ExecuteAsync(
        Func<NotesContext, CancellationToken, Task<Result<Unit>>> work,
        bool keepChangesOnFailure,
        CancellationToken cancellationToken)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<NotesContext>();

        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .ExecuteAsync(token => work(context, token), keepChangesOnFailure, cancellationToken);
    }

    public async Task<T> ReadAsync<T>(Func<NotesContext, Task<T>> read)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<NotesContext>());
    }

    public Task<int> CountSetAsideAsync() => ReadAsync(context => context.Database
        .SqlQuery<int>($"select count(*)::int as \"Value\" from messaging.wolverine_dead_letters")
        .SingleAsync());

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
