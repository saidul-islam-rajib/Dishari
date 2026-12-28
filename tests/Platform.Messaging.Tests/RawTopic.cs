using System.Text;
using Confluent.Kafka;

namespace Platform.Messaging.Tests;

internal static class RawTopic
{
    private static readonly TimeSpan _wait = TimeSpan.FromSeconds(20);

    public static async Task RepeatLastAsync(string address, string topic, string text, CancellationToken cancellationToken)
    {
        using var consumer = new ConsumerBuilder<byte[], byte[]>(new ConsumerConfig
        {
            BootstrapServers = address,
            GroupId = Guid.NewGuid().ToString(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumer.Subscribe(topic);

        while (true)
        {
            var record = consumer.Consume(_wait) ?? throw new TimeoutException($"{text} is not in {topic}.");

            if (record.Message.Value is { } value && Encoding.UTF8.GetString(value).Contains(text, StringComparison.Ordinal))
            {
                await SendAsync(address, topic, record.Message, cancellationToken);
                return;
            }
        }
    }

    public static Task SendUnreadableAsync(string address, string topic, CancellationToken cancellationToken) => SendAsync(
        address,
        topic,
        new Message<byte[], byte[]> { Key = "one-key"u8.ToArray(), Value = "{ unreadable"u8.ToArray() },
        cancellationToken);

    private static async Task SendAsync(
        string address,
        string topic,
        Message<byte[], byte[]> message,
        CancellationToken cancellationToken)
    {
        using var producer = new ProducerBuilder<byte[], byte[]>(new ProducerConfig { BootstrapServers = address }).Build();
        await producer.ProduceAsync(topic, message, cancellationToken);
    }
}
