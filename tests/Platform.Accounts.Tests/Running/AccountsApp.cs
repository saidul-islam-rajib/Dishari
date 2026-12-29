using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Accounts.Tests.Running;

public sealed class AccountsApp(Containers containers) : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static JsonSerializerOptions Format => Responses.Format;

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public PretendSignIn SignedIn { get; } = new();

    public Action<IServiceCollection> Customise { get; init; } = _ => { };

    public MovableClock Clock { get; } = new();

    public HttpClient SignIn(params string[] permissions) => SignIn(out _, permissions);

    public HttpClient SignIn(out Guid account, params string[] permissions)
    {
        var client = CreateClient();
        account = SignedIn.Add(client, permissions);
        return client;
    }

    public async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    public Task<T> ReadAsync<T>(Func<AccountsContext, Task<T>> read) =>
        UseAsync(services => read(services.GetRequiredService<AccountsContext>()));

    public ValueTask InitializeAsync()
    {
        _ = Services;
        return ValueTask.CompletedTask;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:database", Database);
        builder.UseSetting("ConnectionStrings:kafka", Kafka);
        builder.UseSetting("Messaging:Service", new NpgsqlConnectionStringBuilder(Database).Database);
        builder.UseSetting("Messaging:SingleCopy", "true");
        builder.UseSetting("PersonalData:CurrentKey", "test");
        builder.UseSetting("PersonalData:Keys:test", TestKeys.Content);
        builder.UseSetting("PersonalData:IndexKey", TestKeys.Index);
        builder.UseSetting("Tokens:Issuer", "https://accounts.test/");
        builder.UseSetting("Tokens:SigningKeys:0", TestKeys.Signing);
        builder.UseSetting("Tokens:EncryptionKeys:0", TestKeys.Encryption);
        builder.UseSetting("Staff:OwnerSetupCode", TestKeys.OwnerSetupCode);
        builder.UseSetting("Messages:Pretend", "true");
        builder.UseSetting("Settings:RefreshAfter", "00:00:00");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            SignedIn.Register(services);
            Customise(services);
        });
    }
}
