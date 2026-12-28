using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Accounts.Application.Settings;
using Platform.Messaging;

namespace Platform.Accounts.Infrastructure.Settings;

public sealed class OwnSettings(IServiceScopeFactory scopes, MessagingOptions messaging) : IHostedService
{
    private const string ResourceName = "settings.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static IReadOnlyList<SettingDeclaration> Read()
    {
        using var stream = typeof(OwnSettings).Assembly.GetManifestResourceStream(ResourceName)!;
        return JsonSerializer.Deserialize<IReadOnlyList<SettingDeclaration>>(stream, _format)!;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var defined = await scope.ServiceProvider.GetRequiredService<SettingDefiner>()
            .DefineAsync(messaging.Service, Read(), cancellationToken);

        if (!defined.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", defined.Errors.Select(error => error.Code)));
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
