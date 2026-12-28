using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Phones;

internal sealed class PhoneStore(AccountsContext context) : IPhoneStore
{
    public Task<Phone?> FindAsync(PhoneId id, CancellationToken cancellationToken) =>
        context.Phones.SingleOrDefaultAsync(phone => phone.Id == id, cancellationToken);

    public Task<Phone?> FindAsync(InstallId installId, CancellationToken cancellationToken) =>
        context.Phones.SingleOrDefaultAsync(phone => phone.InstallId == installId.Value, cancellationToken);

    public void Add(Phone phone) => context.Phones.Add(phone);
}

internal sealed class PhoneMapping : IEntityTypeConfiguration<Phone>
{
    public void Configure(EntityTypeBuilder<Phone> builder)
    {
        builder.HasIndex(phone => phone.InstallId).IsUnique();
        builder.Property(phone => phone.System).HasConversion<string>();
    }
}
