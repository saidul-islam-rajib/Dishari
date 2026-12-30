using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Agreements;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Domain.Recoveries;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Sessions;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.PersonalParts;

internal sealed class AccountPart(AccountsContext context, IPersonalData personalData) : IPersonalPart
{
    public string Name => "account";

    public Type Entity => typeof(Account);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var account = await context.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);
        return account is null
            ? null
            : new
            {
                Id = account.Id.Value,
                account.Name,
                Number = account.NumberContent is { } content ? personalData.Reveal(content) : null,
                Email = account.EmailContent is { } email ? personalData.Reveal(email) : null,
                account.CreatedAt,
                account.ShowsNumber,
            };
    }

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class CodePart(AccountsContext context, TimeProvider clock) : IPersonalPart
{
    public string Name => "codes";

    public Type Entity => typeof(CodeRequest);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(request => request.RequestedAt)
            .Select(request => new { request.RequestedAt, request.Channel, request.Language, request.UsedAt })
            .ToListAsync(cancellationToken);

    public async Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        foreach (var request in await Find(accountId).ToListAsync(cancellationToken))
        {
            request.Forget(clock.GetUtcNow());
        }
    }

    private IQueryable<CodeRequest> Find(AccountId accountId) => context.CodeRequests.Where(request =>
        context.Accounts.Any(account => account.Id == accountId
            && (account.NumberIndex == request.ContactIndex || account.EmailIndex == request.ContactIndex)));
}

internal sealed class SessionPart(AccountsContext context) : IPersonalPart
{
    public string Name => "sessions";

    public Type Entity => typeof(Session);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await (from session in context.Sessions.Where(session => session.AccountId == accountId)
               orderby session.StartedAt
               select new
               {
                   session.StartedAt,
                   session.LastUsedAt,
                   session.EndedAt,
                   session.EndedBy,
                   Phone = context.Phones.Where(phone => phone.Id == session.PhoneId)
                       .Select(phone => new { phone.System, phone.AppVersion, phone.FirstSeenAt, phone.LastSeenAt })
                       .FirstOrDefault(),
               }).ToListAsync(cancellationToken);

    public async Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var subject = accountId.Value.ToString();
        await context.Set<OpenIddictEntityFrameworkCoreToken>()
            .Where(token => token.Subject == subject)
            .ExecuteDeleteAsync(cancellationToken);
        await context.Set<OpenIddictEntityFrameworkCoreAuthorization>()
            .Where(authorization => authorization.Subject == subject)
            .ExecuteDeleteAsync(cancellationToken);
        await context.Sessions.Where(session => session.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class RecoveryPart(AccountsContext context) : IPersonalPart
{
    public string Name => "recoveries";

    public Type Entity => typeof(Recovery);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(recovery => recovery.RequestedAt)
            .Select(recovery => new { recovery.RequestedAt, recovery.ObjectedAt, recovery.DecidedAt, recovery.Approved })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Find(accountId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<Recovery> Find(AccountId accountId) => context.Recoveries.Where(recovery =>
        recovery.AccountId == accountId
        || context.Accounts.Any(account => account.Id == accountId && account.NumberIndex == recovery.NewNumberIndex));
}

internal sealed class AgreementPart(AccountsContext context) : IPersonalPart
{
    public string Name => "agreements";

    public Type Entity => typeof(AgreementAnswer);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(answer => answer.AnsweredAt)
            .Select(answer => new { answer.Key, answer.Version, answer.Accepted, answer.Language, answer.AnsweredAt })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Find(accountId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<AgreementAnswer> Find(AccountId accountId) =>
        context.AgreementAnswers.Where(answer => answer.AccountId == accountId);
}

internal sealed class MembershipPart(AccountsContext context) : IPersonalPart
{
    public string Name => "userTypes";

    public Type Entity => typeof(Membership);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(membership => membership.AskedAt)
            .Select(membership => new
            {
                membership.Type,
                membership.State,
                membership.AskedAt,
                membership.DecidedAt,
                membership.Reason,
            })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Find(accountId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<Membership> Find(AccountId accountId) =>
        context.Memberships.Where(membership => membership.AccountId == accountId);
}

internal sealed class RolePart(AccountsContext context) : IPersonalPart
{
    public string Name => "roles";

    public Type Entity => typeof(RoleGrant);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.RoleGrants
            .Where(grant => grant.AccountId == accountId)
            .Join(context.Roles, grant => grant.RoleId, role => role.Id, (grant, role) => new { role.Name, grant.GivenAt })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.RoleGrants.Where(grant => grant.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class StaffPart(AccountsContext context) : IPersonalPart
{
    public string Name => "staff";

    public Type Entity => typeof(StaffMember);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.Staff
            .Where(member => member.AccountId == accountId)
            .Select(member => new { member.State, member.JoinedAt, member.LastSignedInAt })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.Staff.Where(member => member.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class AuditPart(AccountsContext context) : IPersonalPart
{
    public string Name => "adminActions";

    public Type Entity => typeof(AuditRecord);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var target = accountId.Value.ToString();
        return await context.AuditRecords
            .Where(record => record.By == accountId.Value || record.Target == target)
            .OrderBy(record => record.Id)
            .Select(record => new { record.At, record.Action, record.Reason, ByYou = record.By == accountId.Value })
            .ToListAsync(cancellationToken);
    }

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) => Task.CompletedTask;
}
