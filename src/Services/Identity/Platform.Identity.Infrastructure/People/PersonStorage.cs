using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.People;
using Platform.Identity.Domain.People;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.People;

internal sealed class PersonStore(IdentityContext context) : IPersonStore
{
    public async Task<Person?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.People.FindAsync([new PersonId(accountId)], cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Person>> ListAsync(
        IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken)
    {
        PersonId[] ids = [.. accounts.Select(account => new PersonId(account))];
        return await context.People.AsNoTracking().Where(person => ids.Contains(person.Id))
            .ToDictionaryAsync(person => person.Id.Value, cancellationToken);
    }

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new PersonId(accountId);
        return context.People.Where(person => person.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(Person person) => context.People.Add(person);
}

internal sealed class PersonMapping : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.Property(person => person.Standing).HasJson();
        builder.Ignore(person => person.AccountId);
    }
}
