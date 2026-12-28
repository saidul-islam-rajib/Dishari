using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Platform.Deploy.Checks;

internal sealed record ReceivedAlert(string Name, string Status, string Summary);

internal sealed class AlertInbox : IAsyncDisposable
{
    private readonly ConcurrentQueue<ReceivedAlert> _received = new();
    private readonly WebApplication _app;

    private AlertInbox(WebApplication app) => _app = app;

    public int Port => new Uri(_app.Urls.Single()).Port;

    public static async Task<AlertInbox> OpenAsync(IPAddress address)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server => server.Listen(address, 0));
        var app = builder.Build();
        var inbox = new AlertInbox(app);
        app.MapPost("/", inbox.Receive);
        await app.StartAsync();
        return inbox;
    }

    public bool Has(string name, string status, string text) => _received.Any(alert =>
        alert.Name == name && alert.Status == status && alert.Summary.Contains(text, StringComparison.Ordinal));

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private IResult Receive(JsonElement message)
    {
        foreach (var alert in message.GetProperty("alerts").EnumerateArray())
        {
            _received.Enqueue(new ReceivedAlert(
                alert.GetProperty("labels").GetProperty("alertname").GetString()!,
                alert.GetProperty("status").GetString()!,
                alert.GetProperty("annotations").GetProperty("summary").GetString()!));
        }

        return Results.Ok();
    }
}
