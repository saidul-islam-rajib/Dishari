using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.ServiceDefaults.Configuration;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Kafka;
using Wolverine.Postgresql;

namespace Platform.Messaging;

public static class MessagingRegistration
{
    public const string DatabaseConnection = "database";
    public const string KafkaConnection = "kafka";

    public static IHostApplicationBuilder AddMessaging<TContext>(
        this IHostApplicationBuilder builder,
        IReadOnlyList<Assembly> contracts,
        IReadOnlyList<Assembly> consumers)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Services.AddValidated<MessagingOptions>(builder.Configuration, MessagingOptions.Section);
        var database = builder.Configuration.ReadConnection(DatabaseConnection);
        var kafka = builder.Configuration.ReadConnection(KafkaConnection);

        builder.Services.AddScoped<DomainEventDispatcher>();
        builder.Services.AddScoped<IUnitOfWork, OutboxUnitOfWork<TContext>>();
        builder.Services.AddScoped<IEventPublisher, OutboxEventPublisher<TContext>>();

        var consumed = FindConsumers(consumers);

        builder.UseWolverine(wolverine =>
        {
            wolverine.ServiceName = options.Service;
            wolverine.Durability.Mode = options.SingleCopy ? DurabilityMode.Solo : DurabilityMode.Balanced;
            wolverine.Durability.KeepAfterMessageHandling = options.KeepHandledFor!.Value;
            wolverine.PersistMessagesWithPostgresql(database, options.Schema);
            wolverine.UseEntityFrameworkCoreTransactions();
            wolverine.Policies.AutoApplyTransactions();
            wolverine.Policies.UseDurableOutboxOnAllSendingEndpoints();
            wolverine.OnAnyException().RetryWithCooldown([.. options.RetryDelays]).Then.MoveToErrorQueue();
            wolverine.UseKafka(kafka).AutoProvision().ConfigureConsumers(consumer => consumer.GroupId = options.Service);

            var published = contracts.SelectMany(EventNames.FindEvents).ToArray();

            foreach (var eventType in published.Union(consumed.SelectMany(entry => entry.Events)))
            {
                wolverine.RegisterMessageType(eventType, EventNames.NameOf(eventType));
            }

            Publish(wolverine, options, published);
            Listen(wolverine, options, consumed);
        });

        builder.Services.AddSingleton(new ConsumedEvents([.. consumed.SelectMany(entry => entry.Events).Distinct()]));
        builder.Services.AddHostedService<ConsumerCheck>();
        return builder;
    }

    private static void Publish(WolverineOptions wolverine, MessagingOptions options, IReadOnlyList<Type> events)
    {
        foreach (var topic in events.GroupBy(EventNames.TopicOf))
        {
            wolverine.Publish(rule =>
            {
                foreach (var eventType in topic)
                {
                    rule.Message(eventType);
                }

                rule.ToKafkaTopic(topic.Key).Specification(specification =>
                {
                    specification.NumPartitions = options.Partitions;
                    specification.ReplicationFactor = options.ReplicationFactor;
                });
            });
        }
    }

    private static void Listen(
        WolverineOptions wolverine,
        MessagingOptions options,
        IReadOnlyList<(Type Consumer, Type[] Events)> consumed)
    {
        var discovery = wolverine.Discovery.DisableConventionalDiscovery();

        foreach (var (consumer, _) in consumed)
        {
            discovery.IncludeType(consumer);
        }

        foreach (var topic in consumed.SelectMany(entry => entry.Events).Select(EventNames.TopicOf).Distinct())
        {
            wolverine.ListenToKafkaTopic(topic)
                .BeginAtEarliest()
                .UseDurableInbox()
                .Sequential()
                .Specification(specification =>
                {
                    specification.NumPartitions = options.Partitions;
                    specification.ReplicationFactor = options.ReplicationFactor;
                });
        }
    }

    private static (Type Consumer, Type[] Events)[] FindConsumers(IEnumerable<Assembly> consumers) =>
    [
        .. consumers.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Select(type => (type, FindConsumedEvents(type)))
            .Where(entry => entry.Item2.Length > 0),
    ];

    private static Type[] FindConsumedEvents(Type type) =>
    [
        .. type.GetInterfaces()
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEventConsumer<>))
            .Select(contract => contract.GetGenericArguments()[0]),
    ];
}
