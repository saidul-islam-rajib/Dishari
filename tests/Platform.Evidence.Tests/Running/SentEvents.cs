using System.Text;
using Confluent.Kafka;

namespace Platform.Evidence.Tests.Running;

internal static class SentEvents
{
    private static readonly TimeSpan _arrives = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _quiet = TimeSpan.FromSeconds(3);

    public static List<(string Name, string Body)> ReadAbout(
        this EvidenceApp app, Guid subject, string topic = "evidence.events")
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = app.Kafka,
            GroupId = Guid.NewGuid().ToString(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumer.Subscribe(topic);
        var found = new List<(string Name, string Body)>();

        while (consumer.Consume(found.Count == 0 ? _arrives : _quiet) is { Message: var message })
        {
            if (message.Value.Contains(subject.ToString(), StringComparison.Ordinal))
            {
                found.Add((Encoding.UTF8.GetString(message.Headers.GetLastBytes("message-type")), message.Value));
            }
        }

        return found;
    }
}
