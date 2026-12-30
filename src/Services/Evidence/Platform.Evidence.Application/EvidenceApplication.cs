using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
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

namespace Platform.Evidence.Application;

public static class EvidenceApplication
{
    public static IServiceCollection AddEvidenceApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(EvidenceApplication).Assembly)
            .AddSingleton<StorageMeter>()
            .AddSingleton<ViewMeter>()
            .AddScoped<FileRemover>()
            .AddScoped<FilmFinds>()
            .AddScoped<FileViewer>()
            .AddScoped<CarryBlock>()
            .AddScoped<FoundHoles>()
            .AddScoped<FraudCheck>()
            .AddScoped<HoleProof>()
            .AddScoped<MarkingDesk>()
            .AddScoped<MoveRules>()
            .AddScoped<ReportRules>()
            .AddScoped<ReviewDesk>()
            .AddScoped<RiderConfirmation>()
            .AddScoped<RiderDesk>()
            .AddScoped<RideLessons>()
            .AddScoped<RideVideos>()
            .AddScoped<SameHole>()
            .AddScoped<SenderCheck>()
            .AddScoped<StorageRoom>()
            .AddScoped<LiveModelDesk>()
            .AddScoped<SetPackage>()
            .AddScoped<TrainingLine>()
            .AddScoped<ReviewLessons>()
            .AddScoped<UploadLimits>()
            .AddScoped<UploadReader>()
            .AddScoped<ViewStop>()
            .AddScoped<ViewWatch>()
            .AddScoped<VisitProofs>()
            .AddScoped<WatchedViewer>();
}
