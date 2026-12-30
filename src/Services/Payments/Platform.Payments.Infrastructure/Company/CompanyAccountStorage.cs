using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Payments.Application.Company;
using Platform.Payments.Domain.Company;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Company;

internal sealed class CompanyAccountStore(PaymentsContext context) : ICompanyAccountStore
{
    private static readonly Guid _lock = new("6f0d5b1e-6a53-4a0c-9f0e-0c1f0a5d7c11");

    public async Task<IReadOnlyList<CompanyAccount>> ListAsync(CancellationToken cancellationToken)
    {
        await context.CompanyAccounts.LoadAsync(cancellationToken);
        return [.. context.CompanyAccounts.Local];
    }

    public Task<CompanyAccount?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.CompanyAccounts.SingleOrDefaultAsync(account => account.Id == new CompanyAccountId(id), cancellationToken);

    public Task<CompanyAccount?> FindInUseAsync(CancellationToken cancellationToken) =>
        context.CompanyAccounts.SingleOrDefaultAsync(account => account.State == CompanyAccountState.InUse, cancellationToken);

    public Task<bool> IsOneWaitingAsync(CancellationToken cancellationToken) => context.CompanyAccounts.AnyAsync(
        account => account.State == CompanyAccountState.Asked || account.State == CompanyAccountState.Testing, cancellationToken);

    public Task LockAsync(CancellationToken cancellationToken) => context.LockAsync(_lock, cancellationToken);

    public async Task ReplaceAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await FindInUseAsync(cancellationToken) is { } old)
        {
            old.Replace(now);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public void Add(CompanyAccount account) => context.CompanyAccounts.Add(account);
}

internal sealed class CompanyAccountMapping : IEntityTypeConfiguration<CompanyAccount>
{
    public void Configure(EntityTypeBuilder<CompanyAccount> builder)
    {
        builder.Property(account => account.State).HasConversion<string>();
        builder.HasIndex(account => account.State).IsUnique().HasFilter($"state = '{nameof(CompanyAccountState.InUse)}'");
    }
}
