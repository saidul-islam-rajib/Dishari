using FluentValidation;
using Platform.Application;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Live.Application.Access;

namespace Platform.Live.Application.Dangers;

public sealed record ChangeDanger(Guid Id, DangerInput? Danger, int Version, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.change", Id.ToString(), Reason);
}

public sealed class ChangeDangerValidator : AbstractValidator<ChangeDanger>
{
    public ChangeDangerValidator()
    {
        RuleFor(request => request.Danger).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Danger!).SetValidator(new DangerInputValidator()).When(request => request.Danger is not null);
    }
}

public sealed class ChangeDangerHandler(DangerWork work, DangerViewers viewers) : IRequestHandler<ChangeDanger, DangerView>
{
    public async Task<Result<DangerView>> HandleAsync(ChangeDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await work.FindAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<DangerView>(found.Errors);
        }

        var details = request.Danger!.ToDetails();
        var type = await work.CheckChangeAsync(found.Value, details, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<DangerView>(type.Errors);
        }

        var changed = found.Value.Change(details, type.Value.State, work.Stamp(request.Reason));
        return changed.Succeeded
            ? (await viewers.CreateAsync(cancellationToken)).Show(found.Value)
            : Result.Failure<DangerView>(changed.Errors);
    }
}
