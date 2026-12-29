using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record AddDanger(Guid Id, DangerInput? Danger, string? Reason) : ICommand<DangerView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("dangers.add", Id.ToString(), Reason);
}

public sealed class AddDangerValidator : AbstractValidator<AddDanger>
{
    public AddDangerValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Danger).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Danger!).SetValidator(new DangerInputValidator()).When(request => request.Danger is not null);
    }
}

public sealed class AddDangerHandler(IDangerStore dangers, DangerWork work, DangerViewers viewers, ICurrentUser user)
    : IRequestHandler<AddDanger, DangerView>
{
    private const int FirstVersion = 1;

    public async Task<Result<DangerView>> HandleAsync(AddDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new DangerId(request.Id);
        var details = request.Danger!.ToDetails();
        var viewer = await viewers.CreateAsync(cancellationToken);

        if (await dangers.FindAsync(id, cancellationToken) is { } known)
        {
            var first = await dangers.FindChangeAsync(id, FirstVersion, cancellationToken);
            return known.AddedBy == user.AccountId && first?.Facts.Details == details
                ? viewer.Show(known)
                : new Error(DangerErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        var type = await work.CheckAsync(details, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<DangerView>(type.Errors);
        }

        var danger = Danger.Add(id, details, type.Value.State, work.Stamp(request.Reason));
        dangers.Add(danger);
        return viewer.Show(danger);
    }
}
