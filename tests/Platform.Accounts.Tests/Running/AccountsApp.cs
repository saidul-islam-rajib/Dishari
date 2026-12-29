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

namespace Platform.Accounts.Tests.Running;

public sealed class AccountsApp(Containers containers) : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static JsonSerializerOptions Format { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public string Database { get; init; } = containers.NewDatabase();

    public string Kafka { get; init; } = containers.Kafka;

    public ConcurrentDictionary<Guid, string[]> Allowed { get; } = new();

    public Action<IServiceCollection> Customise { get; init; } = _ => { };

    public MovableClock Clock { get; } = new();

    public HttpClient SignIn(params string[] permissions) => SignIn(out _, permissions);

    public HttpClient SignIn(out Guid account, params string[] permissions)
    {
        account = Guid.CreateVersion7();
        Allowed[account] = permissions;
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(HeaderUser.Header, account.ToString());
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
            services.AddScoped<IPermissionChecker>(scope =>
                new ListedPermissions(Allowed, scope.GetRequiredService<RoleAccess>()));
            services.AddScoped<ICurrentUser, HeaderUser>();
            Customise(services);
        });
    }

    private sealed class ListedPermissions(ConcurrentDictionary<Guid, string[]> allowed, RoleAccess roles) : IPermissionChecker
    {
        public Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
            allowed.TryGetValue(accountId, out var permissions)
                ? Task.FromResult(permissions.Contains(permission))
                : roles.IsAllowedAsync(accountId, permission, cancellationToken);
    }

    private sealed class HeaderUser(IHttpContextAccessor accessor) : ICurrentUser
    {
        public const string Header = "X-Test-Account";

        private readonly RequestUser _signedIn = new(accessor);

        public Guid? AccountId =>
            Guid.TryParse(accessor.HttpContext?.Request.Headers[Header], out var account) ? account : _signedIn.AccountId;

        public Guid? SessionId => _signedIn.SessionId;

        public bool HasTwoSteps => accessor.HttpContext?.Request.Headers.ContainsKey(Header) == true || _signedIn.HasTwoSteps;
    }
}
