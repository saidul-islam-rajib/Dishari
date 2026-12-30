using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Access;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Contracts;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Riders;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Trust;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Application.Warnings;
using Platform.Evidence.Contracts;
using Platform.Evidence.Infrastructure.Checks;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Infrastructure.Misuse;
using Platform.Evidence.Infrastructure.Models;
using Platform.Evidence.Infrastructure.Moves;
using Platform.Evidence.Infrastructure.OwnParts;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Infrastructure.Reports;
using Platform.Evidence.Infrastructure.Riders;
using Platform.Evidence.Infrastructure.Rides;
using Platform.Evidence.Infrastructure.Senders;
using Platform.Evidence.Infrastructure.Training;
using Platform.Evidence.Infrastructure.Trust;
using Platform.Evidence.Infrastructure.Uploads;
using Platform.Evidence.Infrastructure.Visits;
using Platform.Evidence.Infrastructure.Warnings;
using Platform.Live.Contracts;
using Platform.Messaging;
using Platform.Persistence;
using Platform.ServiceDefaults.Configuration;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Vision.Contracts;
using Wolverine.EntityFrameworkCore;

namespace Platform.Evidence.Infrastructure;

public static class EvidenceInfrastructure
{
    public static IHostApplicationBuilder AddEvidence(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var database = builder.Configuration.ReadConnection(MessagingRegistration.DatabaseConnection);

        builder.Services.AddEvidenceApplication();
        builder.Services.AddDbContextWithWolverineIntegration<EvidenceContext>(options => options.UseServiceDatabase(database));
        builder.Services.AddDatabaseUpkeep<EvidenceContext>();
        builder.AddMessaging<EvidenceContext>(
            [
                typeof(EvidenceContracts).Assembly,
                typeof(AccountsContracts).Assembly,
                typeof(VisionContracts).Assembly,
                typeof(LiveContracts).Assembly,
                typeof(SettingsDeclared).Assembly,
                typeof(RightsDeclared).Assembly,
            ],
            [typeof(EvidenceInfrastructure).Assembly, typeof(SettingValueConsumer).Assembly, typeof(StaffRightsConsumer).Assembly]);
        builder.AddCalendar();
        builder.AddFileStorage();
        builder.Services.AddSingleton<IUploadKinds>(new UploadKindFile());
        builder.Services.AddSingleton<IDangerTypeCatalog>(new DangerTypeFile());
        builder.Services.AddSingleton(new DangerChecks(CatalogFiles.Read<DangerLimits>(CatalogFiles.HoleMap)));
        builder.Services.AddSingleton(ReportLimitFile.Read());
        builder.Services.AddSingleton(TrustPointFile.Read());
        builder.Services.AddScoped<IMisuseStore, MisuseStore>();
        builder.Services.AddScoped<IReportStore, ReportStore>();
        builder.Services.AddSingleton(RideLimitFile.Read());
        builder.Services.AddSingleton(FindRuleFile.Read());
        builder.Services.AddScoped<IRideStore, RideStore>();
        builder.Services.AddScoped<IRiderStore, RiderStore>();
        builder.Services.AddScoped<IRiderPastStore, RiderPastStore>();
        builder.Services.AddScoped<IDoubtStore, DoubtStore>();
        builder.Services.AddScoped<IReviewStore, ReviewStore>();
        builder.Services.AddScoped<IHoleProofStore, HoleProofStore>();
        builder.Services.AddSingleton(provider => TrainingFile.Read().ToChoices(provider.GetRequiredService<IDangerTypeCatalog>()));
        builder.Services.AddSingleton(provider => TrainingFile.ToRules(provider.GetRequiredService<MarkingChoices>()));
        builder.Services.AddSingleton(provider => TrainingFile.Read().Guide.ToGuide(provider.GetRequiredService<MarkingChoices>()));
        builder.Services.AddScoped<IGuideStore, GuideStore>();
        builder.Services.AddSingleton(_ => TrainingFile.Read().Squares);
        builder.Services.AddSingleton(_ => TrainingFile.Read().Packages);
        builder.Services.AddScoped<IModelStore, ModelStore>();
        builder.Services.AddScoped<ISetStore, SetStore>();
        builder.Services.AddScoped<ITrainingStore, TrainingStore>();
        builder.Services.AddScoped<IUploadStore, UploadStore>();
        builder.Services.AddScoped<ICheckResults, CheckResults>();
        builder.Services.AddScoped<IWarningStore, WarningStore>();
        builder.Services.AddScoped<IMoveStore, MoveStore>();
        builder.Services.AddScoped<IViewStore, ViewStore>();
        builder.Services.AddScoped<IVisitStore, VisitStore>();
        builder.Services.AddScoped<IRemovalList, RemovalList>();
        builder.Services.AddOwnParts<EvidenceParts>();
        builder.Services.AddScoped<ISenderStore, SenderStore>();
        builder.Services.AddScoped<IStorageLedger, StorageLedger>();
        builder.AddSettings<EvidenceContext>(typeof(EvidenceInfrastructure).Assembly);
        builder.AddAccess<EvidenceContext>(PermissionNames.ReadFrom(typeof(Permissions)));
        return builder;
    }
}
