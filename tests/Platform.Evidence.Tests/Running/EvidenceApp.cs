using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Testing;

namespace Platform.Evidence.Tests.Running;

public sealed class EvidenceApp(Containers containers) : WebApplicationFactory<Program>
{
    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public string StorageAddress { get; init; } = containers.Storage.Address;

    public string StorageKey { get; init; } = containers.Storage.EvidenceKey;

    public PretendSignIn SignedIn { get; } = new();

    public MovableClock Clock { get; } = new();

    public HttpClient SignIn(params string[] permissions)
    {
        var client = CreateClient();
        SignedIn.Add(client, permissions);
        return client;
    }

    public async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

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
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);
        });
    }
}
