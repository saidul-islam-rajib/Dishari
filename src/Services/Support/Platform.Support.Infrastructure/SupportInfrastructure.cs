using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Contacts;
using Platform.Messages;
using Platform.Messaging;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Http;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Support.Application;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Application.Numbers;
using Platform.Support.Application.Offices;
using Platform.Support.Application.Safety;
using Platform.Support.Application.Sharing;
using Platform.Support.Application.Tickets;
using Platform.Support.Contracts;
using Platform.Support.Infrastructure.Alerts;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Numbers;
using Platform.Support.Infrastructure.Offices;
using Platform.Support.Infrastructure.OwnParts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Infrastructure.Safety;
using Platform.Support.Infrastructure.Sharing;
using Platform.Support.Infrastructure.Tickets;
using Platform.Tracking.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Support.Infrastructure;

public static class SupportInfrastructure
{
    public static IHostApplicationBuilder AddSupport(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddSupportApplication();
        builder.Services.AddDbContextWithWolverineIntegration<SupportContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<SupportContext>();
        builder.AddMessaging<SupportContext>(
            [typeof(SupportContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly, typeof(TripStarted).Assembly, typeof(TripLooksUnusual).Assembly],
            [typeof(SupportInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddScoped<INumberStore, NumberStore>();
        builder.Services.AddOwnParts<SupportParts>();
        builder.Services.AddScoped<IContactStore, ContactStore>();
        builder.Services.AddScoped<IAlertStore, AlertStore>();
        builder.Services.AddScoped<IDutyStore, DutyStore>();
        builder.Services.AddScoped<DutyRoom>();
        builder.Services.AddScoped<AlertDesk>();
        builder.Services.AddScoped<AlertWarnings>();
        builder.Services.AddScoped<DutyMessages>();
        builder.Services.AddValidated<AlertOptions>(builder.Configuration, AlertOptions.Section);
        builder.Services.AddRepeatedWork<AlertWatch>();
        builder.Services.AddScoped<ICleaner, AlertCleaner>();
        builder.Services.AddScoped<ITicketStore, TicketStore>();
        builder.Services.AddScoped<IOfficeStore, OfficeStore>();
        builder.Services.AddScoped<ICleaner, VisitCleaner>();
        builder.Services.AddScoped<TicketRoom>();
        builder.Services.AddScoped<TicketDesk>();
        builder.Services.AddScoped<ComplaintDesk>();
        builder.Services.AddSingleton<IComplaintChoices, ComplaintFile>();
        var facts = builder.Services.AddValidated<RideFactOptions>(builder.Configuration, RideFactOptions.Section);
        builder.Services.AddHttpClient<IRideFacts, RidesTellFacts>(client =>
        {
            client.BaseAddress = new Uri(builder.Configuration.GetRequiredSection($"services:{RidesTellFacts.Service}:http:0").Value!);
            client.Timeout = facts.AnswerWithin!.Value;
            client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, facts.Key);
        });
        builder.Services.AddScoped<OwnTickets>();
        builder.Services.AddValidated<TicketOptions>(builder.Configuration, TicketOptions.Section);
        builder.Services.AddRepeatedWork<TicketWatch>();
        builder.Services.AddScoped<ICleaner, TicketCleaner>();
        builder.Services.AddValidated<CleaningOptions>(builder.Configuration, CleaningOptions.Section);
        builder.Services.AddRepeatedWork<CleaningService>();
        builder.Services.AddScoped<AlertMessages>();
        builder.Services.AddScoped<ContactAsking>();
        builder.Services.AddScoped<ContactMessages>();
        builder.Services.AddSingleton<IPhoneNumberReader, PhoneNumberReader>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        var pages = builder.Services.AddValidated<ContactOptions>(builder.Configuration, ContactOptions.Section);
        builder.Services.AddSingleton(new StopPage(pages.StopPage));
        builder.Services.AddSingleton(new RidePage(pages.RidePage));
        builder.Services.AddScoped<IShareChoiceStore, ShareChoiceStore>();
        builder.Services.AddScoped<ShareMessages>();
        builder.Services.AddScoped<ShareSender>();
        builder.Services.AddScoped<ICleaner, ShareCleaner>();
        builder.Services.AddScoped<ISafetyStore, SafetyStore>();
        builder.Services.AddScoped<SafetyRoom>();
        builder.Services.AddScoped<SafetySilence>();
        builder.Services.AddScoped<ICleaner, SafetyCleaner>();
        builder.Services.AddRepeatedWork<SafetyWatch>();
        builder.AddMessages();
        builder.AddCalendar();
        builder.AddSettings<SupportContext>(typeof(SupportInfrastructure).Assembly);
        builder.AddAccess<SupportContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
