using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Audit;

public sealed record ListAuditRecords(
    Guid? By,
    string? Action,
    string? Target,
    DateTimeOffset? From,
    DateTimeOffset? Until,
    Guid? Before,
    int? Size) : IQuery<Page<AuditRecord>>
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

public sealed class ListAuditRecordsHandler(IAuditReader records) : IRequestHandler<ListAuditRecords, Page<AuditRecord>>
{
    public async Task<Result<Page<AuditRecord>>> HandleAsync(ListAuditRecords request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        return (await records.ListAsync(request, size + 1, cancellationToken)).ToPage(size);
    }
}
