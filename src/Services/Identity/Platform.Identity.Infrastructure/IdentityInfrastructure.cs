using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Identity.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Lessons;
using Platform.Identity.Application.Licences;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Contracts;
using Platform.Identity.Infrastructure.Checks;
using Platform.Identity.Infrastructure.Lessons;
using Platform.Identity.Infrastructure.Licences;
using Platform.Identity.Infrastructure.OwnParts;
using Platform.Identity.Infrastructure.Papers;
using Platform.Identity.Infrastructure.People;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Infrastructure.Riders;
using Platform.Identity.Infrastructure.Rules;
using Platform.Identity.Infrastructure.WorkPhotos;
using Platform.Messaging;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Wolverine.EntityFrameworkCore;

namespace Platform.Identity.Infrastructure;

public static class IdentityInfrastructure
{
    public static IHostApplicationBuilder AddIdentity(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddIdentityApplication();
        builder.Services.AddDbContextWithWolverineIntegration<IdentityContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<IdentityContext>();
        builder.AddMessaging<IdentityContext>(
            [typeof(IdentityContracts).Assembly, typeof(SettingsDeclared).Assembly, typeof(RightsDeclared).Assembly, typeof(AccountDeleted).Assembly],
            [typeof(IdentityInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.Services.AddSingleton<IPaperCatalog, PaperFile>();
        builder.Services.AddSingleton<ILessonBook, LessonFile>();
        builder.Services.AddScoped<IRuleStore, RuleStore>();
        builder.Services.AddScoped<IRiderStore, RiderStore>();
        builder.Services.AddScoped<IBeforeCommit, StandingAnnouncer>();
        builder.Services.AddValidated<StandingOptions>(builder.Configuration, StandingOptions.Section);
        builder.Services.AddRepeatedWork<StandingWatch>();
        builder.Services.AddRepeatedWork<LicenceWatch>();
        builder.Services.AddSingleton<IServiceList, ServiceFile>();
        builder.Services.AddScoped<ILicenceStore, LicenceStore>();
        builder.Services.AddScoped<ICleaner, PaperCleaner>();
        builder.Services.AddScoped<IPersonStore, PersonStore>();
        builder.Services.AddScoped<ICheckStore, CheckStore>();
        builder.Services.AddScoped<IPaperStore, PaperStore>();
        builder.Services.AddScoped<IWorkPhotoStore, WorkPhotoStore>();
        builder.Services.AddOwnParts<IdentityParts>();
        builder.Services.AddValidated<PersonalDataOptions>(builder.Configuration, PersonalDataOptions.Section);
        builder.Services.AddSingleton<IPersonalData, PersonalData>();
        builder.Services.AddValidated<CleaningOptions>(builder.Configuration, CleaningOptions.Section);
        builder.Services.AddRepeatedWork<CleaningService>();
        builder.AddCalendar();
        builder.AddSettings<IdentityContext>(typeof(IdentityInfrastructure).Assembly);
        builder.AddAccess<IdentityContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
