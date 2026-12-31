using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Platform.Application;
using Platform.Support.Application.Tickets;
using Platform.Testing;

namespace Platform.Support.Tests.Running;

public sealed class SupportApp(Containers containers) : WebApplicationFactory<Program>
{
    public const string StopPage = "https://platform.example/stop-contact";

    public const string RidePage = "https://platform.example/ride";

    private static readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public IMessageSender? Sender { get; init; }

    public string RidesAddress { get; init; } = "http://rides.test";

    public IRideFacts? Rides { get; init; }

    public HeardEvents? Heard { get; init; }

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
        builder.UseSetting("Contacts:StopPage", StopPage);
        builder.UseSetting("Contacts:RidePage", RidePage);
        builder.UseSetting("Messages:Pretend", "true");
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.UseSetting("services:rides:http:0", RidesAddress);
        builder.UseSetting("RideFacts:Key", _key);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);

            if (Heard is not null)
            {
                services.Replace(ServiceDescriptor.Scoped<IEventPublisher>(_ => Heard));
            }

            if (Rides is not null)
            {
                services.RemoveAll<IRideFacts>();
                services.AddSingleton(Rides);
            }

            if (Sender is not null)
            {
                services.RemoveAll<IMessageSender>();
                services.AddSingleton(Sender);
            }
        });
    }
}
