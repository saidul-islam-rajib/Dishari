using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers.Catalog;
using Platform.Evidence.Contracts;
using Platform.Live.Application;
using Platform.Live.Application.Access;
using Platform.Live.Application.Conditions;
using Platform.Live.Application.Corrections;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.HoleMap;
using Platform.Live.Application.Rides;
using Platform.Live.Application.RoadLetters;
using Platform.Live.Application.Roads;
using Platform.Live.Contracts;
using Platform.Live.Infrastructure.Conditions;
using Platform.Live.Infrastructure.Corrections;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Infrastructure.DangerTypes;
using Platform.Live.Infrastructure.OwnParts;
using Platform.Live.Infrastructure.Persistence;
using Platform.Live.Infrastructure.Rides;
using Platform.Live.Infrastructure.RoadLetters;
using Platform.Live.Infrastructure.Roads;
using Platform.Messaging;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Live.Infrastructure;

public static class LiveInfrastructure
{
    public static IHostApplicationBuilder AddLive(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddLiveApplication();
        builder.Services.AddDbContextWithWolverineIntegration<LiveContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<LiveContext>();
        builder.AddMessaging<LiveContext>(
            [typeof(LiveContracts).Assembly, typeof(EvidenceContracts).Assembly, typeof(AccountDeleted).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly],
            [typeof(LiveInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddSingleton<IDangerTypeCatalog>(new DangerTypeFile());
        var times = builder.Services.AddValidated<HoleMapTimes>(builder.Configuration, HoleMapTimes.Section);
        builder.Services.AddSingleton(new HoleMapOptions(times.RefreshAfter!.Value));
        builder.Services.AddSingleton(DangerRuleFile.Read());
        builder.Services.AddSingleton<IConditionCatalog>(new ConditionFile());
        builder.Services.AddScoped<IConditionStore, ConditionStore>();
        builder.Services.AddScoped<IDangerStore, DangerStore>();
        builder.Services.AddScoped<IDoubtStore, DoubtStore>();
        builder.Services.AddScoped<IJudgedHoleStore, JudgedHoleStore>();
        builder.Services.AddScoped<IRoadStore, RoadStore>();
        builder.Services.AddScoped<ILandmarkStore, LandmarkStore>();
        builder.Services.AddScoped<IRoadLetterStore, RoadLetterStore>();
        builder.Services.AddOwnParts<LiveParts>();
        builder.Services.AddScoped<ICorrectionStore, CorrectionStore>();
        builder.Services.AddScoped<IRideReportStore, RideReportStore>();
        builder.Services.AddScoped<IDangerTypeStore, DangerTypeStore>();
        builder.AddSettings<LiveContext>(typeof(LiveInfrastructure).Assembly);
        builder.AddAccess<LiveContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
