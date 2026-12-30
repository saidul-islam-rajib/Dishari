using Microsoft.EntityFrameworkCore;
using Platform.Support.Application.Alerts;
using Platform.Support.Domain.Alerts;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Alerts;

public sealed class DutyStore(SupportContext context) : IDutyStore
{
    public async Task<DutyMember?> FindAsync(DutyMemberId id, CancellationToken cancellationToken) =>
        await context.DutyMembers.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<DutyMember>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.DutyMembers.AsNoTracking()
            .Where(member => member.Until > now).OrderBy(member => member.Since).ToListAsync(cancellationToken);

    public void Add(DutyMember member) => context.DutyMembers.Add(member);

    public void Remove(DutyMember member) => context.DutyMembers.Remove(member);
}
