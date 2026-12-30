using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Identity.Contracts.Events;
using Platform.Persistence;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Work;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Work;

public sealed class WorkOptions
{
    public const string Section = "Work";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class WorkWatch(IServiceScopeFactory scopes, WorkOptions options, TimeProvider clock, ILogger<WorkWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<SilentRiders>().SendOfflineAsync(cancellationToken);
}

public sealed class RiderConsumer(RiderNews news) : IEventConsumer<RiderProfileChanged>
{
    public Task HandleAsync(RiderProfileChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var (account, mayRide, vehicle, seats, goodUntil, isWoman, version) = integrationEvent;
        return news.LearnAsync(account, new RiderStanding(mayRide, vehicle, seats, goodUntil, isWoman, version), cancellationToken);
    }
}

public sealed class WorkStore(RidesContext context) : IWorkStore
{
    public Task LockAsync(Guid accountId, CancellationToken cancellationToken) => context.LockAsync(accountId, cancellationToken);

    public Task<Rider?> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderId(accountId);
        return context.Riders.SingleOrDefaultAsync(rider => rider.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListSilentAsync(DateTimeOffset seenBefore, CancellationToken cancellationToken) =>
        [.. (await context.Riders.Where(rider => rider.IsOnline && rider.SeenAt < seenBefore)
            .Select(rider => rider.Id).ToListAsync(cancellationToken)).Select(id => id.Value)];

    public async Task<IReadOnlyList<RiskNotice>> ListNoticesAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.RiskNotices.AsNoTracking().Where(notice => notice.Until > now)
            .OrderBy(notice => notice.Until).ThenBy(notice => notice.Id).ToListAsync(cancellationToken);

    public Task<RiskNotice?> FindNoticeAsync(RiskNoticeId id, CancellationToken cancellationToken) =>
        context.RiskNotices.SingleOrDefaultAsync(notice => notice.Id == id, cancellationToken);

    public Task<StreetCode?> FindStreetCodeAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new StreetCodeId(accountId);
        return context.StreetCodes.SingleOrDefaultAsync(code => code.Id == id, cancellationToken);
    }

    public Task<StreetCode?> FindStreetCodeAsync(string code, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.StreetCodes.Where(one => one.Code == code && one.GoodUntil > now).OrderByDescending(one => one.GoodUntil).FirstOrDefaultAsync(cancellationToken);

    public void Add(StreetCode code) => context.StreetCodes.Add(code);

    public void Remove(StreetCode code) => context.StreetCodes.Remove(code);

    public void Add(Rider rider) => context.Riders.Add(rider);

    public void Add(RiskNotice notice) => context.RiskNotices.Add(notice);

    public Task CountTripAsync(Guid accountId, int metres, CancellationToken cancellationToken)
    {
        var id = new RiderId(accountId);
        return context.Riders.Where(rider => rider.Id == id).ExecuteUpdateAsync(
            change => change.SetProperty(rider => rider.Trips, rider => rider.Trips + 1).SetProperty(rider => rider.Metres, rider => rider.Metres + metres),
            cancellationToken);
    }

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderId(accountId);
        var code = new StreetCodeId(accountId);
        await context.StreetCodes.Where(one => one.Id == code).ExecuteDeleteAsync(cancellationToken);
        await context.Riders.Where(rider => rider.Id == id).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class StreetCodeMapping : IEntityTypeConfiguration<StreetCode>
{
    public void Configure(EntityTypeBuilder<StreetCode> builder) => builder.HasIndex(code => code.Code);
}

internal sealed class RiderMapping : IEntityTypeConfiguration<Rider>
{
    public void Configure(EntityTypeBuilder<Rider> builder)
    {
        builder.Property(rider => rider.Standing).HasJson();
        builder.Property(rider => rider.Choices).HasJson();
        builder.Property(rider => rider.Home!).HasJson().IsRequired(false);
        builder.HasIndex(rider => rider.SeenAt).HasFilter("is_online");
        builder.Property(rider => rider.Version).IsConcurrencyToken();
    }
}

internal sealed class RiskNoticeMapping : IEntityTypeConfiguration<RiskNotice>
{
    public void Configure(EntityTypeBuilder<RiskNotice> builder)
    {
        builder.Property(notice => notice.Corners).HasJson();
        builder.HasIndex(notice => notice.Until);
    }
}
