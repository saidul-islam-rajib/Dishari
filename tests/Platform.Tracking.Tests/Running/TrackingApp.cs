using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Testing;

namespace Platform.Tracking.Tests.Running;

public sealed class TrackingApp(Containers containers) : WebApplicationFactory<Program>
{
    private static readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public string? Places { get; init; }

    public string InsideKey { get; } = _key;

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
        builder.UseSetting("PersonalData:CurrentKey", "test");
        builder.UseSetting("PersonalData:Keys:test", _key);
        builder.UseSetting("PersonalData:IndexKey", _key);
        builder.UseSetting("ConnectionStrings:places", Places ?? containers.Places);
        builder.UseSetting("Inside:Key", InsideKey);
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);
        });
    }
}
