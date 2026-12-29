using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DangerChangeView(
    int Version,
    DangerChangeKind Kind,
    DangerFacts Facts,
    DateTimeOffset ChangedAt,
    Guid? ChangedBy,
    string? Reason);

public sealed record ReadDangerHistory(Guid Id, int? Before, int? Size) : IQuery<Page<DangerChangeView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ReadDangerHistoryValidator : AbstractValidator<ReadDangerHistory>
{
    public ReadDangerHistoryValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ReadDangerHistoryHandler(IDangerStore dangers)
    : IRequestHandler<ReadDangerHistory, Page<DangerChangeView>>
{
    public async Task<Result<Page<DangerChangeView>>> HandleAsync(
        ReadDangerHistory request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new DangerId(request.Id);

        if (await dangers.FindAsync(id, cancellationToken) is null)
        {
            return new Error(DangerErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var size = request.Size ?? PageSize.Default;
        var changes = await dangers.ListChangesAsync(id, request.Before ?? int.MaxValue, size + 1, cancellationToken);
        return changes
            .Select(change => new DangerChangeView(
                change.Version, change.Kind, change.Facts, change.ChangedAt, change.ChangedBy, change.Reason))
            .ToPage(size);
    }
}
