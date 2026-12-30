using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Talk.Domain;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Infrastructure.Persistence;

public sealed class TalkContext(DbContextOptions<TalkContext> options)
    : ServiceContext(options, TalkDomain.Assembly, typeof(TalkContext).Assembly)
{
    internal DbSet<Chat> Chats => Set<Chat>();

    internal DbSet<ChatSubject> ChatSubjects => Set<ChatSubject>();

    internal DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    internal DbSet<Call> Calls => Set<Call>();

    internal DbSet<ChatWish> ChatWishes => Set<ChatWish>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
