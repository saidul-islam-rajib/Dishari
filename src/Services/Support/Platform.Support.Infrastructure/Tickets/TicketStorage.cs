using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Tickets;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Tickets;

public sealed class TicketOptions
{
    public const string Section = "Tickets";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class TicketWatch(
    IServiceScopeFactory scopes, TicketOptions options, TimeProvider clock, ILogger<TicketWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<TicketRoom>().WatchAsync(cancellationToken);
}

internal sealed class TicketCleaner(SupportContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketDays);
        var old = clock.GetUtcNow().AddDays(-days);
        await context.Tickets
            .Where(ticket => ticket.State == TicketState.Closed && (ticket.HasLeft || ticket.ClosedAt < old))
            .ExecuteDeleteAsync(cancellationToken);
    }
}

public sealed class TicketStore(SupportContext context) : ITicketStore
{
    public async Task<SupportTicket?> FindAsync(SupportTicketId id, CancellationToken cancellationToken) =>
        await context.Tickets.FindAsync([id], cancellationToken);

    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public async Task<long> NextNumberAsync(CancellationToken cancellationToken) =>
        (await context.Database.SqlQuery<long>($"""select nextval('ticket_numbers') as "Value" """)
            .ToListAsync(cancellationToken))[0];

    public async Task<IReadOnlyList<SupportTicket>> ListOwnAsync(
        Guid accountId, int most, CancellationToken cancellationToken) =>
        await context.Tickets.AsNoTracking().Where(ticket => ticket.AccountId == accountId)
            .OrderBy(ticket => ticket.State == TicketState.Closed).ThenByDescending(ticket => ticket.ChangedAt)
            .Take(most).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SupportTicket>> ListAsync(int mostClosed, CancellationToken cancellationToken) =>
    [
        .. await context.Tickets.AsNoTracking().Where(ticket => ticket.State == TicketState.Open)
            .OrderBy(ticket => ticket.AnswerBy).ToListAsync(cancellationToken),
        .. await context.Tickets.AsNoTracking().Where(ticket => ticket.State == TicketState.Answered)
            .OrderBy(ticket => ticket.ChangedAt).ToListAsync(cancellationToken),
        .. await context.Tickets.AsNoTracking().Where(ticket => ticket.State == TicketState.Closed)
            .OrderByDescending(ticket => ticket.ClosedAt).Take(mostClosed).ToListAsync(cancellationToken),
    ];

    public Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.Tickets.CountAsync(ticket => ticket.AccountId == accountId && ticket.OpenedAt > since, cancellationToken);

    public Task<bool> HasAboutTripAsync(Guid accountId, Guid tripId, CancellationToken cancellationToken) =>
        context.Tickets.AnyAsync(ticket => ticket.AccountId == accountId && ticket.TripId == tripId, cancellationToken);

    public Task<int> CountMessagesAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.TicketMessages.CountAsync(message => message.By == accountId && message.At > since, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountOpenAsync(CancellationToken cancellationToken) =>
        await context.Tickets.Where(ticket => ticket.State != TicketState.Closed && ticket.InCharge != null)
            .GroupBy(ticket => ticket.InCharge!.Value)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

    public async Task<IReadOnlyList<SupportTicketId>> ListWithoutPersonAsync(
        IReadOnlyList<Guid> members, CancellationToken cancellationToken) =>
        await context.Tickets
            .Where(ticket => ticket.State != TicketState.Closed
                && (ticket.InCharge == null || !members.Contains(ticket.InCharge.Value)))
            .OrderBy(ticket => ticket.OpenedAt).Select(ticket => ticket.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SupportTicketId>> ListLateAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.Tickets
            .Where(ticket => ticket.State == TicketState.Open && ticket.LateAt == null && ticket.AnswerBy < now)
            .OrderBy(ticket => ticket.AnswerBy).Select(ticket => ticket.Id).ToListAsync(cancellationToken);

    public async Task<TicketMessage?> FindMessageAsync(TicketMessageId id, CancellationToken cancellationToken) =>
        await context.TicketMessages.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<TicketMessage>> ListMessagesAsync(SupportTicketId id, CancellationToken cancellationToken) =>
        await context.TicketMessages.Where(message => message.TicketId == id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TicketMessage>> ListMessagesAsync(
        IReadOnlyList<SupportTicketId> ids, CancellationToken cancellationToken) =>
        await context.TicketMessages.AsNoTracking().Where(message => ids.Contains(message.TicketId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TicketStep>> ListStepsAsync(SupportTicketId id, CancellationToken cancellationToken) =>
        await context.TicketSteps.Where(step => step.TicketId == id).ToListAsync(cancellationToken);

    public async Task<SupportMember?> FindMemberAsync(SupportMemberId id, CancellationToken cancellationToken) =>
        await context.SupportMembers.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> ReadNamesAsync(CancellationToken cancellationToken) =>
        (await context.SupportMembers.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(member => member.Id.Value, member => member.Name);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.SupportMembers.Where(member => member.Id == new SupportMemberId(accountId))
            .ExecuteDeleteAsync(cancellationToken);
        await context.Tickets.Where(ticket => ticket.AccountId == accountId && ticket.State == TicketState.Closed)
            .ExecuteDeleteAsync(cancellationToken);

        foreach (var ticket in await context.Tickets.Where(ticket => ticket.AccountId == accountId).ToListAsync(cancellationToken))
        {
            ticket.Leave();
        }

        foreach (var ticket in await context.Tickets.Where(ticket => ticket.OtherId == accountId).ToListAsync(cancellationToken))
        {
            ticket.ForgetOther();
        }
    }

    public void Add(SupportTicket ticket) => context.Tickets.Add(ticket);

    public void Add(TicketMessage message) => context.TicketMessages.Add(message);

    public void Add(TicketStep step) => context.TicketSteps.Add(step);

    public void Add(SupportMember member) => context.SupportMembers.Add(member);
}

internal sealed class SupportTicketMapping : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.Property(ticket => ticket.Kind).HasConversion<string>();
        builder.Property(ticket => ticket.State).HasConversion<string>();
        builder.HasIndex(ticket => ticket.Number).IsUnique();
        builder.HasIndex(ticket => new { ticket.AccountId, ticket.OpenedAt });
        builder.HasIndex(ticket => new { ticket.State, ticket.AnswerBy });
        builder.HasIndex(ticket => ticket.OtherId);
    }
}

internal sealed class TicketMessageMapping : IEntityTypeConfiguration<TicketMessage>
{
    public void Configure(EntityTypeBuilder<TicketMessage> builder)
    {
        builder.HasOne<SupportTicket>().WithMany().HasForeignKey(message => message.TicketId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(message => new { message.By, message.At });
    }
}

internal sealed class TicketStepMapping : IEntityTypeConfiguration<TicketStep>
{
    public void Configure(EntityTypeBuilder<TicketStep> builder)
    {
        builder.Property(step => step.Kind).HasConversion<string>();
        builder.HasOne<SupportTicket>().WithMany().HasForeignKey(step => step.TicketId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(step => new { step.TicketId, step.At });
    }
}
