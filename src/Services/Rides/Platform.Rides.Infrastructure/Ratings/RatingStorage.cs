using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Rides.Application.Ratings;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Ratings;

internal sealed class RatingChoiceFile : IRatingChoices
{
    private const string Resource = "rating-choices.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public IReadOnlyList<RatingChoice> All { get; } = Read();

    private static RatingChoice[] Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<RatingChoice[]>(stream, _format)!;
    }
}

public sealed class RatingStore(RidesContext context) : IRatingStore
{
    public Task<Rating?> FindAsync(RatingId id, CancellationToken cancellationToken) =>
        context.Ratings.SingleOrDefaultAsync(rating => rating.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Rating>> ListOfTripAsync(Guid tripId, CancellationToken cancellationToken) =>
        await context.Ratings.Where(rating => rating.TripId == tripId).ToListAsync(cancellationToken);

    public async Task<RatingSum> SumAsync(Guid accountId, TripPerson person, DateTimeOffset now, CancellationToken cancellationToken) =>
        await Shown(accountId, person, now)
            .GroupBy(rating => rating.AboutId)
            .Select(group => new RatingSum(group.Average(rating => rating.Stars), group.Count()))
            .SingleOrDefaultAsync(cancellationToken) ?? new RatingSum(0, 0);

    public async Task<IReadOnlyList<PraiseCount>> CountPraiseAsync(
        Guid accountId, TripPerson person, IReadOnlyCollection<string> praise, DateTimeOffset now, CancellationToken cancellationToken) =>
        await Shown(accountId, person, now)
            .SelectMany(rating => rating.Choices)
            .Where(choice => praise.Contains(choice))
            .GroupBy(choice => choice)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Select(group => new PraiseCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Rating>> ListToLookAtAsync(CancellationToken cancellationToken) =>
        await context.Ratings.AsNoTracking().Where(rating => rating.NeedsLook).OrderBy(rating => rating.At).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Rating>> ListLowAsync(Guid accountId, int lowStars, CancellationToken cancellationToken) =>
        await context.Ratings.AsNoTracking()
            .Where(rating => rating.AboutId == accountId && rating.Stars <= lowStars)
            .OrderByDescending(rating => rating.At)
            .ToListAsync(cancellationToken);

    public void Add(Rating rating) => context.Ratings.Add(rating);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.Ratings.Where(rating => rating.AboutId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.Ratings.Where(rating => rating.ById == accountId)
            .ExecuteUpdateAsync(change => change.SetProperty(rating => rating.ById, (Guid?)null), cancellationToken);
    }

    private IQueryable<Rating> Shown(Guid accountId, TripPerson person, DateTimeOffset now) => context.Ratings.AsNoTracking()
        .Where(rating => rating.AboutId == accountId && rating.About == person && rating.State == RatingState.Counted && rating.ShowsAt <= now);
}

internal sealed class RatingMapping : IEntityTypeConfiguration<Rating>
{
    public void Configure(EntityTypeBuilder<Rating> builder)
    {
        builder.Property(rating => rating.About).HasConversion<string>();
        builder.Property(rating => rating.State).HasConversion<string>();
        builder.HasIndex(rating => new { rating.TripId, rating.About }).IsUnique();
        builder.HasIndex(rating => new { rating.AboutId, rating.About, rating.ShowsAt });
        builder.HasIndex(rating => rating.ById);
        builder.HasIndex(rating => rating.At, "ratings_to_look_at").HasFilter("needs_look");
        builder.Property(rating => rating.Version).IsConcurrencyToken();
    }
}
