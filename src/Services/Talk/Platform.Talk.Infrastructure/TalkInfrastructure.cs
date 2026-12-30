using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messages;
using Platform.Messaging;
using Platform.Messaging.Changes;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Support.Contracts.Events;
using Platform.Talk.Application;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Calls;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;
using Platform.Talk.Contracts;
using Platform.Talk.Infrastructure.Calls;
using Platform.Talk.Infrastructure.Chats;
using Platform.Talk.Infrastructure.Notices;
using Platform.Talk.Infrastructure.OwnParts;
using Platform.Talk.Infrastructure.Persistence;
using Platform.Tracking.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Talk.Infrastructure;

public static class TalkInfrastructure
{
    public static IHostApplicationBuilder AddTalk(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddTalkApplication();
        builder.Services.AddDbContextWithWolverineIntegration<TalkContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<TalkContext>();
        builder.AddMessaging<TalkContext>(
            [typeof(TalkContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(TripAccepted).Assembly, typeof(ArrivalChanged).Assembly, typeof(TicketAnswered).Assembly],
            [typeof(TalkInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddOwnParts<TalkParts>();
        builder.Services.AddScoped<IChatStore, ChatStore>();
        builder.Services.AddScoped<ICallStore, CallStore>();
        var calls = builder.Services.AddValidated<CallOptions>(builder.Configuration, CallOptions.Section);

        if (calls.Pretend && builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Pretend calls can't be used in production.");
        }

        if (calls.Pretend)
        {
            builder.Services.AddSingleton<ICallCompany, PretendCallCompany>();
        }
        else
        {
            builder.Services.AddSingleton<ICallCompany, NoCallCompany>();
        }

        builder.Services.AddHostedService<CallWatch>();
        builder.AddMessages();
        builder.Services.AddSingleton<INoticeKinds, NoticeKindFile>();
        builder.Services.AddScoped<INoticeStore, NoticeStore>();
        builder.Services.AddScoped<INewsStore, NewsStore>();
        builder.Services.AddScoped<IPhoneBook, PhoneBook>();
        builder.Services.AddScoped<IRidePeople, ChatStore>();
        builder.Services.AddScoped<ICleaner, NoticeCleaner>();
        var notices = builder.Services.AddValidated<NoticeOptions>(builder.Configuration, NoticeOptions.Section);

        if (notices.Pretend && builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Pretend notices can't be used in production.");
        }

        if (notices.Pretend)
        {
            builder.Services.AddSingleton<IPushCompany, PretendPushCompany>();
        }
        else
        {
            builder.Services.AddSingleton<IPushCompany, NoPushCompany>();
        }

        builder.Services.AddHostedService<NoticeWatch>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.AddChanges<TalkContext>();
        builder.AddSettings<TalkContext>(typeof(TalkInfrastructure).Assembly);
        builder.AddAccess<TalkContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
