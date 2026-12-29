using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.Sessions;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Sessions;

internal sealed class SessionStore(AccountsContext context) : ISessionStore, IOpenSessions
{
    public Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken) =>
        context.Sessions.SingleOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<bool> IsOpenAsync(Guid sessionId, CancellationToken cancellationToken) =>
        context.Sessions.AnyAsync(session => session.Id == new SessionId(sessionId) && session.EndedAt == null, cancellationToken);

    public async Task<IReadOnlyList<Session>> ListOpenAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.Sessions
            .Where(session => session.AccountId == accountId && session.EndedAt == null)
            .OrderByDescending(session => session.LastUsedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Session>> ListOpenAsync(PhoneId phoneId, CancellationToken cancellationToken) =>
        await context.Sessions
            .Where(session => session.PhoneId == phoneId && session.EndedAt == null)
            .ToListAsync(cancellationToken);

    public Task<bool> WasUsedAsync(AccountId accountId, PhoneId phoneId, CancellationToken cancellationToken) =>
        context.Sessions.AnyAsync(
            session => session.AccountId == accountId && session.PhoneId == phoneId, cancellationToken);

    public void Add(Session session) => context.Sessions.Add(session);
}

internal sealed class SessionMapping : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.Property(session => session.EndedBy).HasConversion<string>();
        builder.Ignore(session => session.IsOpen);
        builder.HasOne<Account>().WithMany().HasForeignKey(session => session.AccountId);
        builder.HasOne<Phone>().WithMany().HasForeignKey(session => session.PhoneId);
        builder.HasIndex(session => session.PhoneId).IsUnique().HasFilter("ended_at is null");
    }
}
