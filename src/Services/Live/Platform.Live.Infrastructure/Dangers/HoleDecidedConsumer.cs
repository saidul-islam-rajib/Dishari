using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.Dangers;

public sealed class HoleDecidedConsumer(IServiceScopeFactory scopes) : IEventConsumer<HoleDecided>
{
    public async Task HandleAsync(HoleDecided integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var holes = scope.ServiceProvider.GetRequiredService<JudgedHoles>();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => holes.KeepAsync(Read(integrationEvent), token), keepChangesOnFailure: false, cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException(
                $"Hole {integrationEvent.HoleId} was refused: {string.Join(", ", kept.Errors.Select(error => error.Code))}");
        }
    }

    private static HoleVerdict Read(HoleDecided decided)
    {
        var details = decided.Details;
        return new HoleVerdict(
            decided.HoleId,
            decided.Number,
            decided.Approved,
            new DangerDetails
            {
                Type = details.Type,
                Place = Place.Create(details.Latitude, details.Longitude),
                Direction = details.Direction,
                Lane = details.Lane is { } lane ? Enum.Parse<RoadLane>(lane) : null,
                Road = Enum.Parse<RoadKind>(details.Road),
                Height = Enum.Parse<RoadHeight>(details.Height),
                NearOtherRoad = details.NearOtherRoad,
                Size = details.Size is { } size
                    ? new DangerSize(size.DepthCm, size.WidthCm, size.LengthCm, size.SharpEdge)
                    : null,
                ChosenLevel = details.ChosenLevel is { } level ? Enum.Parse<DangerLevel>(level) : null,
                Source = Enum.Parse<DangerSource>(details.Source),
                Note = details.Note,
            },
            decided.SeenAt,
            decided.DecidedBy,
            decided.DecidedAt,
            decided.Reason);
    }
}

internal sealed class JudgedHoleStore(LiveContext context) : IJudgedHoleStore
{
    public async Task<bool> LearnAsync(DangerId id, int number, CancellationToken cancellationToken)
    {
        if (await context.JudgedHoles.FindAsync([id], cancellationToken) is not { } hole)
        {
            hole = new JudgedHole(id);
            context.JudgedHoles.Add(hole);
        }

        return hole.Learn(number);
    }
}

internal sealed class JudgedHoleMapping : IEntityTypeConfiguration<JudgedHole>
{
    public void Configure(EntityTypeBuilder<JudgedHole> builder)
    {
        builder.Property(hole => hole.Id).ValueGeneratedNever();
        builder.Property(hole => hole.Number).IsConcurrencyToken();
    }
}
