using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Platform.ServiceDefaults.Logging;

public sealed class PrivateLogProcessor(PrivateText privateText) : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord data)
    {
        ArgumentNullException.ThrowIfNull(data);
        data.Body = Hide(data.Body);
        data.FormattedMessage = Hide(data.FormattedMessage);
        data.Attributes = data.Attributes?
            .Select(attribute => KeyValuePair.Create(attribute.Key, HideValue(attribute.Key, attribute.Value)))
            .ToArray();

        if (data.Exception is { } exception)
        {
            data.Attributes =
            [
                .. data.Attributes ?? [],
                KeyValuePair.Create<string, object?>("exception.type", exception.GetType().FullName),
                KeyValuePair.Create<string, object?>("exception.stacktrace", privateText.Hide(exception.ToString())),
            ];
            data.Exception = null;
        }
    }

    private string? Hide(string? text) => text is null ? null : privateText.Hide(text);

    private object? HideValue(string key, object? value)
    {
        if (value is null)
        {
            return null;
        }

        var named = $"{key}={value}";
        var hidden = privateText.Hide(named);
        return hidden == named ? value : hidden[(hidden.IndexOf('=', StringComparison.Ordinal) + 1)..];
    }
}
