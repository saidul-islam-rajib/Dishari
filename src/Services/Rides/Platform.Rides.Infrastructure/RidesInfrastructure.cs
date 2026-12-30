using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Contacts;
using Platform.Identity.Contracts.Events;
using Platform.Messaging;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Contracts.Events;
using Platform.Persistence;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Routes;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Contracts;
using Platform.Rides.Infrastructure.Areas;
using Platform.Rides.Infrastructure.Changes;
using Platform.Rides.Infrastructure.Fines;
using Platform.Rides.Infrastructure.Offers;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Infrastructure.Persistence;
using Platform.Rides.Infrastructure.Prices;
using Platform.Rides.Infrastructure.Routes;
using Platform.Rides.Infrastructure.Trips;
using Platform.Rides.Infrastructure.Work;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Http;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Tracking.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Rides.Infrastructure;

public static class RidesInfrastructure
{
    public static IHostApplicationBuilder AddRides(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddRidesApplication();
        builder.Services.AddDbContextWithWolverineIntegration<RidesContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<RidesContext>();
        builder.AddMessaging<RidesContext>(
            [typeof(RidesContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(ServiceLicenceChanged).Assembly, typeof(RiderApproachChanged).Assembly, typeof(OrderFinished).Assembly, typeof(EarnerFineTaken).Assembly],
            [typeof(RidesInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        var options = builder.Services.AddValidated<RideOptions>(builder.Configuration, RideOptions.Section);

        if (options.Pretend && builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Pretend rides can't be used in production.");
        }

        builder.Services.AddSingleton(new LicenceNeed(!options.Pretend));
        builder.Services.AddSingleton<IRideKinds, RideKindFile>();
        builder.Services.AddScoped<IAreaStore, AreaStore>();
        builder.Services.AddScoped<IPriceStore, PriceStore>();
        builder.Services.AddScoped<IQuoteStore, QuoteStore>();
        builder.Services.AddValidated<QuoteOptions>(builder.Configuration, QuoteOptions.Section);
        builder.Services.AddScoped<ICleaner, QuoteCleaner>();
        builder.Services.AddScoped<ICleaner, TripSettler>();
        builder.Services.AddScoped<IWorkStore, WorkStore>();
        builder.Services.AddValidated<WorkOptions>(builder.Configuration, WorkOptions.Section);
        builder.Services.AddHostedService<WorkWatch>();
        builder.Services.AddScoped<IOfferStore, OfferStore>();
        var nearby = builder.Services.AddValidated<NearbyOptions>(builder.Configuration, NearbyOptions.Section);
        var inside = builder.Configuration.ReadValidated<InsideOptions>(InsideOptions.Section);
        builder.Services.AddHttpClient<INearbyRiders, TrackingRiders>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration.GetRequiredSection($"services:{TrackingRiders.Service}:http:0").Value!);
            client.Timeout = nearby.AnswerWithin!.Value;
            client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, inside.Key);
        });
        builder.Services.AddValidated<OfferOptions>(builder.Configuration, OfferOptions.Section);
        builder.Services.AddHostedService<SearchWatch>();
        builder.Services.AddValidated<ChangeOptions>(builder.Configuration, ChangeOptions.Section);
        builder.Services.AddScoped<IChangeSignals, DatabaseSignals>();
        builder.Services.AddSingleton<ChangeFeed>();
        builder.Services.AddSingleton<IChangeFeed>(services => services.GetRequiredService<ChangeFeed>());
        builder.Services.AddSingleton(new NpgsqlConnectionStringBuilder(database));
        builder.Services.AddHostedService<SignalListener>();
        builder.Services.AddScoped<IFineStore, FineStore>();
        builder.Services.AddScoped<ITripStore, TripStore>();
        builder.Services.AddSingleton<IPhoneNumberReader, PhoneNumberReader>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.Services.AddOwnParts<RideParts>();
        builder.Services.AddScoped<IMapCompany, PretendMap>();
        builder.AddCalendar();
        builder.AddSettings<RidesContext>(typeof(RidesInfrastructure).Assembly);
        builder.AddAccess<RidesContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
