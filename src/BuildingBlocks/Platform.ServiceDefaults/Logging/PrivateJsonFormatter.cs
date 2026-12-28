using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace Platform.ServiceDefaults.Logging;

public sealed class PrivateJsonFormatter(PrivateText privateText, TimeProvider clock) : ConsoleFormatter(FormatterName)
{
    public const string FormatterName = "private-json";

    public override void Write<TState>(
        in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider,
        TextWriter textWriter)
    {
        ArgumentNullException.ThrowIfNull(textWriter);
        var line = new Dictionary<string, object?>
        {
            ["time"] = clock.GetUtcNow(),
            ["level"] = logEntry.LogLevel.ToString(),
            ["category"] = logEntry.Category,
            ["event"] = logEntry.EventId.Name,
            ["message"] = privateText.Hide(logEntry.Formatter(logEntry.State, logEntry.Exception)),
            ["exception"] = logEntry.Exception is { } exception ? privateText.Hide(exception.ToString()) : null,
            ["trace"] = System.Diagnostics.Activity.Current?.TraceId.ToString(),
        };

        textWriter.WriteLine(JsonSerializer.Serialize(line));
    }
}
