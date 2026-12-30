using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Application.Alerts;

public interface IDutyStore
{
    Task<DutyMember?> FindAsync(DutyMemberId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<DutyMember>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken);

    void Add(DutyMember member);

    void Remove(DutyMember member);
}

public sealed record MemberOnDuty(Guid AccountId, DateTimeOffset Since, DateTimeOffset Until);

public sealed record DutyView(DateTimeOffset? Until, IReadOnlyList<MemberOnDuty> OnDuty);

public sealed class DutyRoom(IDutyStore duty, IPermissionChecker permissions, ICurrentUser user, TimeProvider clock)
{
    public async Task<IReadOnlyList<DutyMember>> ListAsync(CancellationToken cancellationToken)
    {
        var members = new List<DutyMember>();

        foreach (var member in await duty.ListAsync(clock.GetUtcNow(), cancellationToken))
        {
            if (await permissions.IsAllowedAsync(member.Id.Value, Permissions.AnswerAlerts, cancellationToken))
            {
                members.Add(member);
            }
        }

        return members;
    }

    public async Task<DutyView> ShowAsync(CancellationToken cancellationToken)
    {
        var members = await ListAsync(cancellationToken);
        return new DutyView(
            members.SingleOrDefault(member => member.Id.Value == user.AccountId)?.Until,
            [.. members.Select(member => new MemberOnDuty(member.Id.Value, member.Since, member.Until))]);
    }
}

public sealed record ReadDuty : IQuery<DutyView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);
}

public sealed class ReadDutyHandler(DutyRoom room) : IRequestHandler<ReadDuty, DutyView>
{
    public async Task<Result<DutyView>> HandleAsync(ReadDuty request, CancellationToken cancellationToken) =>
        await room.ShowAsync(cancellationToken);
}

public sealed record BeginDuty(string? Language) : ICommand<Unit>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);
}

public sealed class BeginDutyValidator : AbstractValidator<BeginDuty>
{
    public BeginDutyValidator() => RuleFor(request => request.Language).HasLanguageForm();
}

public sealed class BeginDutyHandler(
    IDutyStore duty, ISettings settings, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<BeginDuty, Unit>
{
    public async Task<Result<Unit>> HandleAsync(BeginDuty request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new DutyMemberId(user.AccountId!.Value);
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.DutyHours);
        var now = clock.GetUtcNow();
        var member = await duty.FindAsync(id, cancellationToken);

        if (member is null)
        {
            member = new DutyMember(id);
            duty.Add(member);
        }

        var numberContent = user.PhoneNumber is { } number ? personalData.Protect(number) : null;
        member.Begin(numberContent, request.Language!, now, now.AddHours(hours));
        return Unit.Value;
    }
}

public sealed record EndDuty : ICommand<Unit>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);
}

public sealed class EndDutyHandler(IDutyStore duty, ICurrentUser user) : IRequestHandler<EndDuty, Unit>
{
    public async Task<Result<Unit>> HandleAsync(EndDuty request, CancellationToken cancellationToken)
    {
        if (await duty.FindAsync(new DutyMemberId(user.AccountId!.Value), cancellationToken) is { } member)
        {
            duty.Remove(member);
        }

        return Unit.Value;
    }
}
