using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messaging;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Access;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Contracts;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Infrastructure.Persistence;
using Platform.Tracking.Infrastructure.Places;
using StackExchange.Redis;
using Wolverine.EntityFrameworkCore;

namespace Platform.Tracking.Infrastructure;

public static class TrackingInfrastructure
{
    public static IHostApplicationBuilder AddTracking(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddTrackingApplication();
        builder.Services.AddDbContextWithWolverineIntegration<TrackingContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<TrackingContext>();
        builder.AddMessaging<TrackingContext>(
            [typeof(TrackingContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(TripAccepted).Assembly],
            [typeof(TrackingInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        var options = builder.Services.AddValidated<PlaceBookOptions>(builder.Configuration, PlaceBookOptions.Section);
        var places = ConfigurationOptions.Parse(builder.Configuration.ReadConnection("places"));
        places.AbortOnConnectFail = false;
        places.BacklogPolicy = BacklogPolicy.FailFast;
        places.AsyncTimeout = (int)options.AnswerWithin!.Value.TotalMilliseconds;
        builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(places));
        builder.Services.AddSingleton<PlaceDatabase>();
        builder.Services.AddSingleton<IPlaceBook, RedisPlaceBook>();
        builder.Services.AddSingleton<ITrackBook, RedisTrackBook>();
        builder.Services.AddScoped<IMeetingStore, MeetingStore>();
        builder.Services.AddValidated<MeetingOptions>(builder.Configuration, MeetingOptions.Section);
        builder.Services.AddScoped<ICleaner, MeetingCleaner>();
        builder.Services.AddOwnParts<MeetingParts>();
        builder.AddSettings<TrackingContext>(typeof(TrackingInfrastructure).Assembly);
        builder.AddAccess<TrackingContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
