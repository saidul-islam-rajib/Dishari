using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.ServiceDefaults.Http;

namespace Platform.Testing;

public sealed class PretendSignIn
{
    private const string Header = "X-Test-Account";
    private const string NumberHeader = "X-Test-Number";
    private const string SessionHeader = "X-Test-Session";

    private readonly ConcurrentDictionary<Guid, string[]> _allowed = new();

    public Guid Add(HttpClient client, params string[] permissions)
    {
        ArgumentNullException.ThrowIfNull(client);
        var account = Guid.CreateVersion7();
        Use(client, account, permissions);
        return account;
    }

    public void Use(HttpClient client, Guid account, params string[] permissions)
    {
        ArgumentNullException.ThrowIfNull(client);
        _allowed[account] = permissions;
        client.DefaultRequestHeaders.Add(Header, account.ToString());
    }

    public static Guid AccountOf(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        return Guid.Parse(client.DefaultRequestHeaders.GetValues(Header).Single());
    }

    public static void AddPhone(HttpClient client, Guid account)
    {
        ArgumentNullException.ThrowIfNull(client);
        client.DefaultRequestHeaders.Add(Header, account.ToString());
        client.DefaultRequestHeaders.Add(SessionHeader, Guid.CreateVersion7().ToString());
    }

    public static void GiveNumber(HttpClient client, string number)
    {
        ArgumentNullException.ThrowIfNull(client);
        client.DefaultRequestHeaders.Remove(NumberHeader);
        client.DefaultRequestHeaders.Add(NumberHeader, number);
    }

    public void Change(Guid account, params string[] permissions) => _allowed[account] = permissions;

    public void Register(IServiceCollection services)
    {
        var real = services.Last(service => service.ServiceType == typeof(IPermissionChecker));
        services.AddScoped<IPermissionChecker>(scope => new ListedPermissions(_allowed, Create<IPermissionChecker>(real, scope)));

        if (services.LastOrDefault(service => service.ServiceType == typeof(IStaffFinder)) is { } finder)
        {
            services.AddScoped<IStaffFinder>(scope => new ListedStaff(_allowed, Create<IStaffFinder>(finder, scope)));
        }

        services.AddScoped<ICurrentUser, HeaderUser>();
    }

    private static T Create<T>(ServiceDescriptor real, IServiceProvider scope) => (T)(
        real.ImplementationFactory?.Invoke(scope)
        ?? ActivatorUtilities.CreateInstance(scope, real.ImplementationType!));

    private sealed class ListedPermissions(ConcurrentDictionary<Guid, string[]> allowed, IPermissionChecker real) : IPermissionChecker
    {
        public Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
            allowed.TryGetValue(accountId, out var permissions)
                ? Task.FromResult(permissions.Contains(permission))
                : real.IsAllowedAsync(accountId, permission, cancellationToken);
    }

    private sealed class ListedStaff(ConcurrentDictionary<Guid, string[]> allowed, IStaffFinder real) : IStaffFinder
    {
        public async Task<IReadOnlyList<Guid>> ListAllowedAsync(string permission, CancellationToken cancellationToken) =>
        [
            .. (await real.ListAllowedAsync(permission, cancellationToken)).Where(member => !allowed.ContainsKey(member)),
            .. allowed.Where(member => member.Value.Contains(permission)).Select(member => member.Key),
        ];
    }

    private sealed class HeaderUser(IHttpContextAccessor accessor) : ICurrentUser
    {
        private readonly RequestUser _signedIn = new(accessor);

        public Guid? AccountId =>
            Guid.TryParse(accessor.HttpContext?.Request.Headers[Header], out var account) ? account : _signedIn.AccountId;

        public Guid? SessionId =>
            Guid.TryParse(accessor.HttpContext?.Request.Headers[SessionHeader], out var session) ? session : _signedIn.SessionId;

        public string? PhoneNumber =>
            accessor.HttpContext?.Request.Headers[NumberHeader].FirstOrDefault() ?? _signedIn.PhoneNumber;

        public bool HasTwoSteps => accessor.HttpContext?.Request.Headers.ContainsKey(Header) == true || _signedIn.HasTwoSteps;
    }
}
