using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Platform.Application;
using Platform.Rides.Application.Offers;
using Platform.Testing;

namespace Platform.Rides.Tests.Running;

public sealed class RidesApp(Containers containers) : WebApplicationFactory<Program>
{
    private static readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public bool NeedsLicence { get; init; }

    public string InsideKey { get; } = _key;

    public string SupportKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public PretendSignIn SignedIn { get; } = new();

    public PretendNearby Nearby { get; } = new();

    public HeardEvents? Heard { get; init; }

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
        builder.UseSetting("Rides:Pretend", NeedsLicence ? "false" : "true");
        builder.UseSetting("Offers:LookEvery", "1.00:00:00");
        builder.UseSetting("Changes:SignEvery", "00:00:01");
        builder.UseSetting("Inside:Key", _key);
        builder.UseSetting("Inside:Callers:Support", SupportKey);
        builder.UseSetting("services:tracking:http:0", "http://tracking.test");
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<INearbyRiders>(Nearby);
            SignedIn.Register(services);

            if (Heard is not null)
            {
                services.Replace(ServiceDescriptor.Scoped<IEventPublisher>(_ => Heard));
            }
        });
    }
}
