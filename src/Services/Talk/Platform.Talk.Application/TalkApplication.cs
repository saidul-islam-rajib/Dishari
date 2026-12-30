using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Talk.Application.Calls;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;

namespace Platform.Talk.Application;

public static class TalkApplication
{
    public static IServiceCollection AddTalkApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(TalkApplication).Assembly)
            .AddScoped<ChatReader>()
            .AddScoped<ChatNews>()
            .AddScoped<SendingRules>()
            .AddScoped<CallDesk>()
            .AddScoped<CallKeeper>()
            .AddScoped<NoticeDesk>()
            .AddScoped<RideNotices>()
            .AddScoped<PushWork>()
            .AddScoped<InboxReader>();
}
