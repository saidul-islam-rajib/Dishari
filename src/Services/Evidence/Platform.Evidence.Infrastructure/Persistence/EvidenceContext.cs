using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Evidence.Domain;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Domain.Moves;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Senders;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;
using Platform.Evidence.Domain.Visits;
using Platform.Evidence.Domain.Warnings;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Evidence.Infrastructure.Persistence;

public sealed class EvidenceContext(DbContextOptions<EvidenceContext> options)
    : ServiceContext(options, EvidenceDomain.Assembly, typeof(EvidenceContext).Assembly)
{
    internal DbSet<Report> Reports => Set<Report>();

    internal DbSet<ReviewDecision> ReviewDecisions => Set<ReviewDecision>();

    internal DbSet<KnownHole> KnownHoles => Set<KnownHole>();

    internal DbSet<StaffViewer> StaffViewers => Set<StaffViewer>();

    internal DbSet<ViewedFile> ViewedFiles => Set<ViewedFile>();

    internal DbSet<MisuseStep> MisuseSteps => Set<MisuseStep>();

    internal DbSet<WrongWarning> WrongWarnings => Set<WrongWarning>();

    internal DbSet<SuddenMove> SuddenMoves => Set<SuddenMove>();

    internal DbSet<SuddenPlace> SuddenPlaces => Set<SuddenPlace>();

    internal DbSet<Visit> Visits => Set<Visit>();

    internal DbSet<TrainingPicture> TrainingPictures => Set<TrainingPicture>();

    internal DbSet<PotholeModel> PotholeModels => Set<PotholeModel>();

    internal DbSet<LiveChange> LiveChanges => Set<LiveChange>();

    internal DbSet<TrainingSet> TrainingSets => Set<TrainingSet>();

    internal DbSet<GuidePicture> GuidePictures => Set<GuidePicture>();

    internal DbSet<SetPicture> SetPictures => Set<SetPicture>();

    internal DbSet<RoadSquare> RoadSquares => Set<RoadSquare>();

    internal DbSet<Upload> Uploads => Set<Upload>();

    internal DbSet<Ride> Rides => Set<Ride>();

    internal DbSet<Sender> Senders => Set<Sender>();

    internal DbSet<UploadPart> UploadParts => Set<UploadPart>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
