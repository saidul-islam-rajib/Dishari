using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Live.Domain;
using Platform.Live.Domain.Conditions;
using Platform.Live.Domain.Corrections;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Domain.Rides;
using Platform.Live.Domain.RoadLetters;
using Platform.Live.Domain.Roads;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Live.Infrastructure.Persistence;

public sealed class LiveContext(DbContextOptions<LiveContext> options)
    : ServiceContext(options, LiveDomain.Assembly, typeof(LiveContext).Assembly)
{
    internal DbSet<DangerType> DangerTypes => Set<DangerType>();

    internal DbSet<Condition> Conditions => Set<Condition>();

    internal DbSet<Danger> Dangers => Set<Danger>();

    internal DbSet<DangerChange> DangerChanges => Set<DangerChange>();

    internal DbSet<DangerDoubt> DangerDoubts => Set<DangerDoubt>();

    internal DbSet<JudgedHole> JudgedHoles => Set<JudgedHole>();

    internal DbSet<RoadLine> RoadLines => Set<RoadLine>();

    internal DbSet<Landmark> Landmarks => Set<Landmark>();

    internal DbSet<RoadLetter> RoadLetters => Set<RoadLetter>();

    internal DbSet<RoadRide> RoadRides => Set<RoadRide>();

    internal DbSet<PlaceCorrection> PlaceCorrections => Set<PlaceCorrection>();

    internal DbSet<RideReport> RideReports => Set<RideReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
