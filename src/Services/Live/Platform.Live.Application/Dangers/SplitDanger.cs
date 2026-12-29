using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record SplitDanger(Guid Id, int Version, IReadOnlyList<DangerInput>? Parts, string? Reason)
    : ICommand<IReadOnlyList<DangerView>>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.split", Id.ToString(), Reason);
}

public sealed class SplitDangerValidator : AbstractValidator<SplitDanger>
{
    private const int FewestParts = 2;

    public SplitDangerValidator(DangerRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        RuleFor(request => request.Parts)
            .Must(parts => parts?.Count >= FewestParts && !parts.Contains(null!))
            .WithErrorCode(DangerErrorCodes.PartsNeeded);
        RuleFor(request => request.Parts)
            .Must(parts => parts is null || parts.Count <= rules.Limits.MaximumTogether)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleForEach(request => request.Parts).SetValidator(new DangerInputValidator());
    }
}

public sealed class SplitDangerHandler(
    IDangerStore dangers,
    DangerWork work,
    DangerViewers viewers,
    IIdentifierSource identifiers) : IRequestHandler<SplitDanger, IReadOnlyList<DangerView>>
{
    public async Task<Result<IReadOnlyList<DangerView>>> HandleAsync(
        SplitDanger request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await work.FindAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<IReadOnlyList<DangerView>>(found.Errors);
        }

        List<(DangerDetails Details, KnownDangerType Type)> parts = [];

        foreach (var details in request.Parts!.Select(part => part.ToDetails()))
        {
            var type = parts.Count == 0
                ? await work.CheckChangeAsync(found.Value, details, cancellationToken)
                : await work.CheckAsync(details, cancellationToken);

            if (!type.Succeeded)
            {
                return Result.Failure<IReadOnlyList<DangerView>>(
                    [.. type.Errors.Select(error => error with { Field = $"parts[{parts.Count}].{error.Field}" })]);
            }

            parts.Add((details, type.Value));
        }

        var stamp = work.Stamp(request.Reason);
        var original = found.Value;
        Danger[] added =
        [
            .. parts.Skip(1).Select(part =>
                original.SplitOff(new DangerId(identifiers.Next()), part.Details, part.Type.State, stamp)),
        ];
        var kept = original.KeepPart(parts[0].Details, parts[0].Type.State, stamp);

        if (!kept.Succeeded)
        {
            return Result.Failure<IReadOnlyList<DangerView>>(kept.Errors);
        }

        Array.ForEach(added, dangers.Add);
        var viewer = await viewers.CreateAsync(cancellationToken);
        return Result.Success<IReadOnlyList<DangerView>>([.. added.Prepend(original).Select(viewer.Show)]);
    }
}
