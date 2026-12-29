using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Domain.Accounts;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Audit;

public sealed record AuditRecordView(
    Guid Id,
    DateTimeOffset At,
    Guid By,
    string? ByName,
    string Action,
    string Target,
    string TargetName,
    string? Reason,
    IReadOnlyList<string> Failures);

public sealed record ListAuditRecords(
    Guid? By,
    string? Action,
    string? Target,
    DateTimeOffset? From,
    DateTimeOffset? Until,
    Guid? Before,
    int? Size) : IQuery<Page<AuditRecordView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewAudit);
}

public sealed class ListAuditRecordsValidator : AbstractValidator<ListAuditRecords>
{
    public ListAuditRecordsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public interface IAuditReader
{
    Task<IReadOnlyList<AuditRecord>> ListAsync(ListAuditRecords filter, int size, CancellationToken cancellationToken);
}

public sealed class ListAuditRecordsHandler(IAuditReader records, IAccountStore accounts, IRoleStore roles)
    : IRequestHandler<ListAuditRecords, Page<AuditRecordView>>
{
    private const string Separator = ", ";

    public async Task<Result<Page<AuditRecordView>>> HandleAsync(ListAuditRecords request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var found = await records.ListAsync(request, size + 1, cancellationToken);
        var people = await accounts.ReadNamesAsync(
            [.. found.SelectMany(ReadIds).Distinct().Select(id => new AccountId(id))], cancellationToken);
        var names = people.Select(person => (person.Key.Value, Name: person.Value))
            .Concat((await roles.ListAsync(cancellationToken)).Select(role => (role.Id.Value, role.Name)))
            .ToDictionary(named => named.Value.ToString(), named => named.Name);

        return found.Select(record => new AuditRecordView(
            record.Id,
            record.At,
            record.By,
            names.GetValueOrDefault(record.By.ToString()),
            record.Action,
            record.Target,
            string.Join(Separator, record.Target.Split(' ').Select(part => names.GetValueOrDefault(part, part))),
            record.Reason,
            record.Failures)).ToPage(size);
    }

    private static IEnumerable<Guid> ReadIds(AuditRecord record) => record.Target.Split(' ')
        .Select(part => Guid.TryParse(part, out var id) ? id : (Guid?)null)
        .OfType<Guid>()
        .Append(record.By);
}
