using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Persistence;
using Platform.Talk.Application.Calls;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Infrastructure.Persistence;

namespace Platform.Talk.Infrastructure.Calls;

public sealed class CallOptions
{
    public const string Section = "Calls";

    public bool Pretend { get; set; }

    [Required]
    public TimeSpan? LookEvery { get; set; }

    [Required]
    public TimeSpan? PassFor { get; set; }

    [Range(16, 128)]
    public int SecretBytes { get; set; }
}

public sealed class CallWatch(IServiceScopeFactory scopes, CallOptions options, TimeProvider clock, ILogger<CallWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.GetRequiredService<CallKeeper>().SettleAsync(cancellationToken);
    }
}

public sealed class NoCallCompany : ICallCompany
{
    public bool IsReady => false;

    public Task<CallPass> LetInAsync(Guid callId, Guid accountId, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No call company is set.");

    public Task CloseAsync(Guid callId, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class PretendCallCompany(CallOptions options, TimeProvider clock) : ICallCompany
{
    private const string Name = "pretend";

    public bool IsReady => true;

    public Task<CallPass> LetInAsync(Guid callId, Guid accountId, CancellationToken cancellationToken) => Task.FromResult(new CallPass(
        Name,
        callId.ToString("N"),
        Convert.ToHexString(RandomNumberGenerator.GetBytes(options.SecretBytes)),
        clock.GetUtcNow() + options.PassFor!.Value));

    public Task CloseAsync(Guid callId, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class CallStore(TalkContext context) : ICallStore
{
    public async Task<Call?> FindAsync(CallId id, CancellationToken cancellationToken)
    {
        var call = await context.Calls.FindAsync([id], cancellationToken);

        if (call is not null && context.Entry(call).State == EntityState.Unchanged)
        {
            await context.Entry(call).ReloadAsync(cancellationToken);
        }

        return call;
    }

    public Task<Call?> FindOpenAsync(Guid accountId, CancellationToken cancellationToken) =>
        Open().Where(call => call.By == accountId || call.To == accountId)
            .OrderByDescending(call => call.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Call>> ListOpenAsync(CancellationToken cancellationToken) =>
        await Open().AsNoTracking().OrderBy(call => call.StartedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<int, Call>> ListAsync(ChatId chatId, IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        numbers.Count == 0
            ? new Dictionary<int, Call>()
            : await context.Calls.AsNoTracking()
                .Where(call => call.ChatId == chatId && numbers.Contains(call.Number))
                .ToDictionaryAsync(call => call.Number, cancellationToken);

    public void Add(Call call) => context.Calls.Add(call);

    private IQueryable<Call> Open() => context.Calls.Where(call => call.EndedAt == null);
}

internal sealed class CallMapping : IEntityTypeConfiguration<Call>
{
    public void Configure(EntityTypeBuilder<Call> builder)
    {
        builder.Property(call => call.State).HasConversion<string>();
        builder.HasOne<Chat>().WithMany().HasForeignKey(call => call.ChatId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(call => new { call.ChatId, call.Number }).IsUnique();
        builder.HasIndex(call => call.StartedAt).HasFilter("ended_at is null");
        builder.HasIndex(call => call.By);
    }
}
