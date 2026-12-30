using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.ServiceDefaults.Configuration;

namespace Platform.Messages;

public sealed class MessageOptions
{
    public const string Section = "Messages";

    public bool Pretend { get; set; }

    [Range(1, 10000)]
    public int PretendInboxSize { get; set; }
}

public static class MessageRegistration
{
    public static void AddMessages(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Services.AddValidated<MessageOptions>(builder.Configuration, MessageOptions.Section);
        builder.Services.AddSingleton<IMessageTexts, MessageTextFiles>();
        builder.Services.AddSingleton<IBrand, MessageTextFiles>();
        builder.Services.AddSingleton<IMessageCarrier, MessageCarrier>();

        if (!options.Pretend)
        {
            return;
        }

        if (builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Pretend messages can't be used in production.");
        }

        builder.Services.AddSingleton<PretendInbox>();
        builder.Services.AddSingleton<IMessageSender, PretendSms>();
        builder.Services.AddSingleton<IMessageSender, PretendCall>();
        builder.Services.AddSingleton<IMessageSender, PretendWhatsApp>();
        builder.Services.AddSingleton<IMessageSender, PretendEmail>();
    }
}
