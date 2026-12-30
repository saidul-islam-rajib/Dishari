using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Memberships;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Memberships;

public sealed record MembershipView(Guid Id, Guid AccountId, string? AccountName, string Type, DateTimeOffset AskedAt)
    : IPersonRecord;

public sealed record ListWaitingMemberships(Guid? After, int? Size) : IQuery<Page<MembershipView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideMemberships);
}

public sealed class ListWaitingMembershipsValidator : AbstractValidator<ListWaitingMemberships>
{
    public ListWaitingMembershipsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListWaitingMembershipsHandler(IMembershipStore memberships, IAccountStore accounts)
    : IRequestHandler<ListWaitingMemberships, Page<MembershipView>>
{
    public async Task<Result<Page<MembershipView>>> HandleAsync(
        ListWaitingMemberships request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var waiting = await memberships.ListWaitingAsync(request.After, size + 1, cancellationToken);
        var names = await accounts.ReadNamesAsync(
            [.. waiting.Select(membership => membership.AccountId).Distinct()], cancellationToken);

        return waiting.Select(membership => new MembershipView(
            membership.Id.Value,
            membership.AccountId.Value,
            names.GetValueOrDefault(membership.AccountId),
            membership.Type,
            membership.AskedAt)).ToPage(size);
    }
}

public sealed record DecideMembership(Guid MembershipId, bool Approve, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideMemberships);

    public AuditSubject Audit =>
        new(Approve ? "memberships.approve" : "memberships.refuse", MembershipId.ToString(), Reason);
}

public sealed class DecideMembershipHandler(
    IMembershipStore memberships,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<DecideMembership, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DecideMembership request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await memberships.FindAsync(new MembershipId(request.MembershipId), cancellationToken) is not { } membership)
        {
            return new Error(MembershipErrorCodes.Unknown, ErrorKind.NotFound, "membershipId");
        }

        return membership.AccountId.Value == user.AccountId
            ? new Error(MembershipErrorCodes.IsSelf, ErrorKind.Forbidden)
            : membership.Decide(request.Approve, request.Reason, identifiers.Next(), clock.GetUtcNow());
    }
}

public sealed record RemoveMembership(Guid AccountId, string? Type, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideMemberships);

    public AuditSubject Audit => new("memberships.remove", $"{AccountId} {Type}", Reason);
}

public sealed class RemoveMembershipHandler(
    OpenTypes types,
    IMembershipStore memberships,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<RemoveMembership, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveMembership request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (types.CheckDecision(request.Type) is { Succeeded: false } elsewhere)
        {
            return Result.Failure<Unit>(elsewhere.Errors);
        }

        return await memberships.FindAsync(new AccountId(request.AccountId), request.Type ?? string.Empty, cancellationToken)
            is { } membership
                ? membership.Remove(request.Reason, identifiers.Next(), clock.GetUtcNow())
                : new Error(MembershipErrorCodes.Unknown, ErrorKind.NotFound, "type");
    }
}

public sealed class AnnounceDecidedMembership(IEventPublisher publisher) : IDomainEventHandler<MembershipDecided>
{
    public Task HandleAsync(MembershipDecided domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var account = domainEvent.AccountId.Value;
        return publisher.PublishAsync(
            new MembershipChanged(account, domainEvent.Type, domainEvent.Approved, domainEvent.OccurredAt),
            account.ToString());
    }
}
