using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Memberships;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Memberships;

internal sealed class MembershipStore(AccountsContext context) : IMembershipStore
{
    public Task<Membership?> FindAsync(MembershipId id, CancellationToken cancellationToken) =>
        context.Memberships.SingleOrDefaultAsync(membership => membership.Id == id, cancellationToken);

    public Task<Membership?> FindAsync(AccountId accountId, string type, CancellationToken cancellationToken) =>
        context.Memberships.SingleOrDefaultAsync(
            membership => membership.AccountId == accountId && membership.Type == type, cancellationToken);

    public async Task<IReadOnlyList<Membership>> ListAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.Memberships.AsNoTracking()
            .Where(membership => membership.AccountId == accountId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Membership>> ListWaitingAsync(
        Guid? after,
        int size,
        CancellationToken cancellationToken)
    {
        var waiting = context.Memberships.AsNoTracking().Where(membership => membership.State == MembershipState.Asked);
        var last = after is null
            ? null
            : await context.Memberships.AsNoTracking()
                .SingleOrDefaultAsync(membership => membership.Id == new MembershipId(after.Value), cancellationToken);

        return await (last is null ? waiting : waiting.Where(membership => membership.AskedAt > last.AskedAt))
            .OrderBy(membership => membership.AskedAt)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    public void Add(Membership membership) => context.Memberships.Add(membership);
}

internal sealed class MembershipMapping : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.HasIndex(membership => new { membership.AccountId, membership.Type }).IsUnique();
        builder.HasIndex(membership => membership.AskedAt).HasFilter("state = 'Asked'");
        builder.Property(membership => membership.State).HasConversion<string>();
        builder.HasOne<Account>().WithMany().HasForeignKey(membership => membership.AccountId);
    }
}

internal sealed class UserTypeFile : IUserTypes
{
    private const string Resource = "user-types.json";

    public IReadOnlyList<UserType> All { get; } = Read();

    private static UserType[] Read()
    {
        using var stream = typeof(UserTypeFile).Assembly.GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<UserType[]>(stream, JsonSerializerOptions.Web)!;
    }
}
