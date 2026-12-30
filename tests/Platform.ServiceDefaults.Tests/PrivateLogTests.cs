using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenTelemetry;
using OpenTelemetry.Logs;
using Platform.ServiceDefaults.Logging;

namespace Platform.ServiceDefaults.Tests;

public sealed class PrivateLogTests
{
    private readonly PrivateText _privateText = SampleApp.Build().Services.GetRequiredService<PrivateText>();

    [Theory]
    [InlineData("Host=db;Password=hunter2;Port=1", "Host=db;Password=[hidden];Port=1")]
    [InlineData("{\"token\": \"abc.def\"}", "{\"token\": \"[hidden]\"}")]
    [InlineData("\"phone_secret\": \"abc-def\"", "\"phone_secret\": \"[hidden]\"")]
    [InlineData("refresh_token=abc", "refresh_token=[hidden]")]
    [InlineData("phoneSecret = abc", "phoneSecret = [hidden]")]
    [InlineData("Authorization: Bearer abc123", "Authorization: Bearer [hidden]")]
    [InlineData("api_key=abc&x=1", "api_key=[hidden]")]
    [InlineData("code: 123456", "code: [hidden]")]
    [InlineData("Sent to +8801712345678 now", "Sent to [hidden] now")]
    [InlineData("Sent to 01712345678", "Sent to [hidden]")]
    [InlineData("eyJhbGci.eyJzdWIi.c2ln", "[hidden]")]
    [InlineData("", "")]
    public void Private_text_is_hidden(string text, string expected) => _privateText.Hide(text).ShouldBe(expected);

    [Theory]
    [InlineData("Order 42 took 1200 ms")]
    [InlineData("The password was changed")]
    [InlineData("status_code: 404")]
    [InlineData("tokens: 3")]
    [InlineData("0199f0a2-1111-7222-8333-123456789012")]
    public void Other_text_is_kept(string text) => _privateText.Hide(text).ShouldBe(text);

    [Fact]
    public void The_console_hides_messages_and_exceptions()
    {
        using var output = new StringWriter();
        var formatter = new PrivateJsonFormatter(_privateText, TimeProvider.System);
        var entry = new LogEntry<string>(
            LogLevel.Error,
            "Sample",
            new EventId(1, "Failed"),
            "password=hunter2",
            new InvalidOperationException("token=abc123"),
            (state, _) => state);

        formatter.Write(entry, null, output);

        output.ToString().ShouldNotContain("hunter2");
        output.ToString().ShouldNotContain("abc123");
        output.ToString().ShouldContain("\"level\":\"Error\"");
    }

    [Fact]
    public void Exported_logs_hide_named_values_and_exceptions()
    {
        var exported = new List<Dictionary<string, object?>>();
        using var factory = LoggerFactory.Create(logging => logging.AddOpenTelemetry(telemetry =>
        {
            telemetry.IncludeFormattedMessage = true;
            telemetry.AddProcessor(new PrivateLogProcessor(_privateText));
            telemetry.AddProcessor(new SimpleLogRecordExportProcessor(new ListExporter(exported)));
        }));

#pragma warning disable CA1848, CA2254, CA1873
        factory.CreateLogger("Sample").LogError(
            new InvalidOperationException("secret=abc123"),
            "Saved {Password} for {Count} and {Nothing}",
            "hunter2",
            5,
            null);
#pragma warning restore CA1848, CA2254, CA1873

        var attributes = exported.ShouldHaveSingleItem();
        attributes["Password"].ShouldBe("[hidden]");
        attributes["Count"].ShouldBe(5);
        attributes["Nothing"].ShouldBeNull();
        attributes["exception.stacktrace"].ShouldBeOfType<string>().ShouldNotContain("abc123");
        attributes["message"].ShouldBeOfType<string>().ShouldNotContain("abc123");
        attributes["raw exception"].ShouldBeNull();
    }

    private sealed class ListExporter(List<Dictionary<string, object?>> records) : BaseExporter<LogRecord>
    {
        public override ExportResult Export(in Batch<LogRecord> batch)
        {
            foreach (var record in batch)
            {
                records.Add(new Dictionary<string, object?>(record.Attributes!)
                {
                    ["message"] = record.FormattedMessage,
                    ["raw exception"] = record.Exception,
                });
            }

            return ExportResult.Success;
        }
    }
}
