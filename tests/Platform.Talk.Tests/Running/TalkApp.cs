using Platform.AccountsDecisions.Contracts.Events;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Platform.Application;
using Platform.Domain;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Talk.Application.Notices;
using Platform.Testing;

namespace Platform.Talk.Tests.Running;

public sealed class TalkApp(Containers containers) : WebApplicationFactory<Program>
{
    private static readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public Containers Containers => containers;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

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

    public IPushCompany? Company { get; init; }

    public bool HasCalls { get; init; } = true;

    public Task HearAsync<TConsumer, TEvent>(TEvent message)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            CancellationToken.None));

    public Task<bool> SetAsync(string key, string value) => UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(new SettingValueChanged("talk", key, value, 2), CancellationToken.None);
        return true;
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:database", Database);
        builder.UseSetting("ConnectionStrings:kafka", Kafka);
        builder.UseSetting("Messaging:Service", new NpgsqlConnectionStringBuilder(Database).Database);
        builder.UseSetting("Messaging:SingleCopy", "true");
        builder.UseSetting("Settings:RefreshAfter", "00:00:00");
        builder.UseSetting("Changes:SignEvery", "00:00:01");
        builder.UseSetting("Calls:Pretend", HasCalls ? "true" : "false");
        builder.UseSetting("Messages:Pretend", "true");
        builder.UseSetting("Notices:Pretend", "true");
        builder.UseSetting("Notices:LookEvery", "1.00:00:00");
        builder.UseSetting("Calls:LookEvery", "1.00:00:00");
        builder.UseSetting("PersonalData:CurrentKey", "test");
        builder.UseSetting("PersonalData:Keys:test", _key);
        builder.UseSetting("PersonalData:IndexKey", _key);
        builder.UseSetting("services:accounts:http:0", "http://accounts.test");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);

            if (Company is not null)
            {
                services.Replace(ServiceDescriptor.Singleton(Company));
            }
        });
    }
}
