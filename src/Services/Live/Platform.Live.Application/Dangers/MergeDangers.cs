using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DangerAt(Guid Id, int Version);

public sealed record MergeDangers(Guid Id, int Version, IReadOnlyList<DangerAt>? Others, string? Reason)
    : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.merge", Id.ToString(), Reason);
}

public sealed class MergeDangersValidator : AbstractValidator<MergeDangers>
{
    public MergeDangersValidator(DangerRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        RuleFor(request => request.Others)
            .Must((request, others) => others is { Count: > 0 }
                && others.Select(other => other?.Id).Append(request.Id).Distinct().Count() == others.Count + 1
                && !others.Contains(null!))
            .WithErrorCode(DangerErrorCodes.OthersNeeded);
        RuleFor(request => request.Others)
            .Must(others => others is null || others.Count < rules.Limits.MaximumTogether)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class MergeDangersHandler(DangerWork work, DangerRules rules, DangerViewers viewers)
    : IRequestHandler<MergeDangers, DangerView>
{
    public async Task<Result<DangerView>> HandleAsync(MergeDangers request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<Danger> found = [];

        foreach (var wanted in request.Others!.Prepend(new DangerAt(request.Id, request.Version)))
        {
            var danger = await work.FindAsync(wanted.Id, wanted.Version, cancellationToken);

            if (!danger.Succeeded)
            {
                return Result.Failure<DangerView>(danger.Errors);
            }

            found.Add(danger.Value);
        }

        var kept = found[0];
        var others = found[1..];
        var allowed = rules.CheckMerge(kept, others);
        var merged = allowed.Succeeded ? kept.Absorb(others, work.Stamp(request.Reason)) : allowed;
        return merged.Succeeded
            ? (await viewers.CreateAsync(cancellationToken)).Show(kept)
            : Result.Failure<DangerView>(merged.Errors);
    }
}
