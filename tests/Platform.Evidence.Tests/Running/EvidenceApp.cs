using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Accounts.Contracts.Events;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Application.Warnings;
using Platform.Evidence.Contracts;
using Platform.Evidence.Infrastructure.Senders;
using Platform.Settings;
using Platform.Testing;

namespace Platform.Evidence.Tests.Running;

public sealed class EvidenceApp(Containers containers) : WebApplicationFactory<Program>
{
    private int _version = 1;

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public string StorageAddress { get; init; } = containers.Storage.Address;

    public string StorageKey { get; init; } = containers.Storage.EvidenceKey;

    public TimeSpan DeleteEvery { get; init; } = TimeSpan.FromHours(1);

    public PretendSignIn SignedIn { get; } = new();

    public MovableClock Clock { get; } = new();

    public HttpClient SignIn(out Guid account, params string[] permissions)
    {
        var client = CreateClient();
        account = SignedIn.Add(client, permissions);
        return client;
    }

    public async Task<HttpClient> SignInAsync(params string[] permissions)
    {
        var client = SignIn(out var account, permissions);
        await LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        return client;
    }

    public Task LearnAsync(AgeChanged change) => UseAsync(async services =>
    {
        await new AgeConsumer(services.GetRequiredService<ISenderStore>())
            .HandleAsync(change, TestContext.Current.CancellationToken);
        return true;
    });

    public Task LeaveAsync(Guid account) => UseAsync(async services =>
    {
        await new LeavingConsumer(
            services.GetRequiredService<ISenderStore>(),
            services.GetRequiredService<IUploadStore>(),
            services.GetRequiredService<IReportStore>(),
            services.GetRequiredService<IMisuseStore>(),
            services.GetRequiredService<IWarningStore>(),
            services.GetRequiredService<IRideStore>(),
            services.GetRequiredService<IVisitStore>(),
            services.GetRequiredService<ITrainingStore>(),
            services.GetRequiredService<IMoveStore>())
            .HandleAsync(new AccountDeleted(account, Clock.GetUtcNow()), TestContext.Current.CancellationToken);
        return true;
    });

    public async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    public Task SetAsync(string key, string value) => UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(
            new SettingValueChanged(EvidenceContracts.Service, key, value, Interlocked.Increment(ref _version)),
            TestContext.Current.CancellationToken);
        return true;
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:database", Database);
        builder.UseSetting("ConnectionStrings:kafka", Kafka);
        builder.UseSetting("Messaging:Service", new NpgsqlConnectionStringBuilder(Database).Database);
        builder.UseSetting("Messaging:SingleCopy", "true");
        builder.UseSetting("Settings:RefreshAfter", "00:00:00");
        builder.UseSetting("Storage:Address", StorageAddress);
        builder.UseSetting("Storage:Key", StorageKey);
        builder.UseSetting("Storage:Retries", "0");
        builder.UseSetting("Storage:DeleteEvery", DeleteEvery.ToString());
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);
        });
    }
}
