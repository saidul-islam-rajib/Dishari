using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Payments.Contracts;
using Platform.Settings;
using Platform.Testing;

namespace Platform.Payments.Tests.Running;

public sealed class PaymentsApp(Containers containers) : WebApplicationFactory<Program>
{
    private static readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private int _version = 1;

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public string Key { get; init; } = _key;

    public PretendSignIn SignedIn { get; } = new();

    public bool HasCompany { get; init; } = true;

    public Guid Payer { get; set; }

    public HeardEvents? Heard { get; init; }

    public MovableClock Clock { get; } = new();

    public Task SetAsync(string key, string value) => UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(
            new SettingValueChanged(PaymentsContracts.Service, key, value, Interlocked.Increment(ref _version)),
            TestContext.Current.CancellationToken);
        return true;
    });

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
        builder.UseSetting("PersonalData:Keys:test", Key);
        builder.UseSetting("PersonalData:IndexKey", _key);
        builder.UseSetting("Company:Pretend", HasCompany ? "true" : "false");
        builder.UseSetting("Company:PretendPage", "http://dashboard.test/pretend-payment/");
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);

            if (Heard is not null)
            {
                services.Replace(ServiceDescriptor.Scoped<IEventPublisher>(_ => Heard));
            }
        });
    }
}
