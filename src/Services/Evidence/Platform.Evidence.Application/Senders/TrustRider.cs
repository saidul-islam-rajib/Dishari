using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;

namespace Platform.Evidence.Application.Senders;

public sealed record TrustView(Guid AccountId, bool Trusted);

public sealed record TrustRider(Guid AccountId, bool Trusted, string? Reason) : ICommand<TrustView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);

    public AuditSubject Audit => new(Trusted ? "riders.trust" : "riders.distrust", AccountId.ToString(), Reason);
}

public sealed class TrustRiderValidator : AbstractValidator<TrustRider>
{
    public TrustRiderValidator() =>
        RuleFor(request => request.AccountId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class TrustRiderHandler(ISenderStore senders) : IRequestHandler<TrustRider, TrustView>
{
    public async Task<Result<TrustView>> HandleAsync(TrustRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kept = (await senders.OpenAsync(request.AccountId, cancellationToken)).Trust(request.Trusted);
        return kept.Succeeded
            ? new TrustView(request.AccountId, request.Trusted)
            : Result.Failure<TrustView>(kept.Errors);
    }
}
