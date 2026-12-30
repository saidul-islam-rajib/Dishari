using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Support.Application;
using Platform.Support.Application.Safety;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Safety;
using Platform.Support.Infrastructure.Alerts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Tracking.Contracts.Events;

namespace Platform.Support.Infrastructure.Safety;

public sealed class SafetyStore(SupportContext context) : ISafetyStore
{
    public Task<SafetyQuestion?> FindAsync(SafetyQuestionId id, CancellationToken cancellationToken) =>
        context.SafetyQuestions.SingleOrDefaultAsync(question => question.Id == id, cancellationToken);

    public Task<SafetyQuestion?> FindOpenAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.SafetyQuestions.AsNoTracking()
            .Where(question => question.AccountId == accountId && question.Answer == null && question.AskedAt > since && !question.IsClosed)
            .OrderByDescending(question => question.AskedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> IsKnownAsync(Guid number, CancellationToken cancellationToken) =>
        context.SafetyQuestions.AnyAsync(question => question.Number == number, cancellationToken);

    public async Task<IReadOnlyList<SafetyQuestion>> ListTripAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var questions = await context.SafetyQuestions.Where(question => question.TripId == tripId).ToListAsync(cancellationToken);

        foreach (var question in questions)
        {
            await context.Entry(question).ReloadAsync(cancellationToken);
        }

        return questions;
    }

    public async Task<IReadOnlyList<SafetyQuestionId>> ListSilentAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        await context.SafetyQuestions
            .Where(question => question.IsCustomer && !question.IsSettled && question.AskedAt <= before)
            .Select(question => question.Id)
            .ToListAsync(cancellationToken);

    public Task LockAsync(Guid tripId, CancellationToken cancellationToken) => context.LockAsync(tripId, cancellationToken);

    public void Add(SafetyQuestion question) => context.SafetyQuestions.Add(question);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.SafetyQuestions.Where(question => question.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}

public sealed class UnusualTripConsumer(SafetyRoom room) : IEventConsumer<TripLooksUnusual>
{
    public Task HandleAsync(TripLooksUnusual integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return room.AskAsync(
            new SafetyCause(
                integrationEvent.Number,
                integrationEvent.TripId,
                integrationEvent.Doubt == TripDoubt.LongStop ? SafetyReason.LongStop : SafetyReason.OtherRoad,
                new AlertPlace(integrationEvent.Latitude, integrationEvent.Longitude, integrationEvent.AccuracyMetres, integrationEvent.At, null, null)),
            integrationEvent.CustomerId,
            integrationEvent.RiderId,
            cancellationToken);
    }
}

public sealed class RideFinishedConsumer(SafetyRoom room) : IEventConsumer<TripFinished>
{
    public Task HandleAsync(TripFinished integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return integrationEvent.IsEarly ? Task.CompletedTask : room.CloseAsync(integrationEvent.TripId, cancellationToken);
    }
}

public sealed class SafetyWatch(IServiceScopeFactory scopes, AlertOptions options, TimeProvider clock, ILogger<SafetyWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<SafetySilence>().LookAsync(cancellationToken);
}

internal sealed class SafetyCleaner(SupportContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var old = clock.GetUtcNow().AddDays(-(await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.SafetyDays));
        await context.SafetyQuestions.Where(question => question.AskedAt < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class SafetyQuestionMapping : IEntityTypeConfiguration<SafetyQuestion>
{
    public void Configure(EntityTypeBuilder<SafetyQuestion> builder)
    {
        builder.Property(question => question.Reason).HasConversion<string>();
        builder.Property(question => question.Answer).HasConversion<string>();
        builder.Property(question => question.Place).HasJson();
        builder.Property(question => question.Version).IsConcurrencyToken();
        builder.HasIndex(question => new { question.Number, question.IsCustomer }).IsUnique();
        builder.HasIndex(question => question.TripId);
        builder.HasIndex(question => new { question.AccountId, question.AskedAt });
        builder.HasIndex(question => new { question.IsSettled, question.AskedAt });
    }
}
