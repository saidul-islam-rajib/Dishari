using Microsoft.Extensions.Configuration;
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
using Platform.ServiceDefaults.Http;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Support.Contracts.Events;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Access;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Application.Shares;
using Platform.Tracking.Contracts;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Infrastructure.Paths;
using Platform.Tracking.Infrastructure.Persistence;
using Platform.Tracking.Infrastructure.Places;
using Platform.Tracking.Infrastructure.Shares;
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
            [typeof(TrackingContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(TripAccepted).Assembly, typeof(TripShareWanted).Assembly],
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
        builder.Services.AddSingleton<IMeetingNotes, RedisMeetingNotes>();
        var roads = builder.Services.AddValidated<RoadOptions>(builder.Configuration, RoadOptions.Section);
        var inside = builder.Configuration.ReadValidated<InsideOptions>(InsideOptions.Section);
        builder.Services.AddHttpClient<IRoads, RideRoads>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration.GetRequiredSection($"services:{RideRoads.Service}:http:0").Value!);
            client.Timeout = roads.AnswerWithin!.Value;
            client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, inside.Key);
        });
        builder.Services.AddScoped<IMeetingStore, MeetingStore>();
        builder.Services.AddValidated<MeetingOptions>(builder.Configuration, MeetingOptions.Section);
        builder.Services.AddScoped<ICleaner, MeetingCleaner>();
        builder.Services.AddValidated<PathOptions>(builder.Configuration, PathOptions.Section);
        builder.Services.AddSingleton<IPathBook, RedisPathBook>();
        builder.Services.AddScoped<IPathStore, PathStore>();
        builder.Services.AddScoped<ICleaner, PathCleaner>();
        builder.Services.AddSingleton(new SharePage(
            builder.Services.AddValidated<ShareOptions>(builder.Configuration, ShareOptions.Section).Page));
        builder.Services.AddScoped<IShareStore, ShareStore>();
        builder.Services.AddOwnParts<MeetingParts>();
        builder.AddSettings<TrackingContext>(typeof(TrackingInfrastructure).Assembly);
        builder.AddAccess<TrackingContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
