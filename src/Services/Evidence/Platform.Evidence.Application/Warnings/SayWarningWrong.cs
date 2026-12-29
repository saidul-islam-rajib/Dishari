using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Warnings;

namespace Platform.Evidence.Application.Warnings;

public interface IWarningStore
{
    Task WaitForTurnAsync(Guid riderId, CancellationToken cancellationToken);

    Task<WrongWarning?> FindAsync(Guid riderId, Guid holeId, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid riderId, DateTimeOffset since, CancellationToken cancellationToken);

    Task ForgetAsync(Guid riderId, CancellationToken cancellationToken);

    void Add(WrongWarning warning);
}

public sealed record SayWarningWrong(Guid HoleId, DateTimeOffset? WarnedAt) : ICommand<Unit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class SayWarningWrongValidator : AbstractValidator<SayWarningWrong>
{
    public SayWarningWrongValidator()
    {
        RuleFor(request => request.HoleId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.WarnedAt).NotNull().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class SayWarningWrongHandler(
    IWarningStore warnings,
    SenderCheck senders,
    ReportLimits limits,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<SayWarningWrong, Unit>
{
    private static readonly TimeSpan _window = TimeSpan.FromHours(24);

    public async Task<Result<Unit>> HandleAsync(SayWarningWrong request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rider = user.AccountId!.Value;
        var now = clock.GetUtcNow();
        var warnedAt = DateTimeOffset.FromUnixTimeMilliseconds(request.WarnedAt!.Value.ToUnixTimeMilliseconds());
        await warnings.WaitForTurnAsync(rider, cancellationToken);
        var known = await warnings.FindAsync(rider, request.HoleId, cancellationToken);

        if (known?.Covers(warnedAt) == true)
        {
            return Unit.Value;
        }

        var allowed = (await senders.ReadStandingAsync(rider, cancellationToken)).CheckReports();

        if (allowed.Succeeded)
        {
            allowed = limits.CheckTime(warnedAt, now, "warnedAt");
        }

        if (allowed.Succeeded)
        {
            allowed = await CheckCountAsync(rider, now, cancellationToken);
        }

        if (!allowed.Succeeded)
        {
            return allowed;
        }

        if (known is null)
        {
            known = new WrongWarning(new WrongWarningId(identifiers.Next()), rider, request.HoleId);
            warnings.Add(known);
        }

        known.Say(warnedAt, identifiers.Next(), now);
        return Unit.Value;
    }

    private async Task<Result<Unit>> CheckCountAsync(Guid rider, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var limit = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.WrongWarningsADay);
        return await warnings.CountAsync(rider, now - _window, cancellationToken) < limit
            ? Unit.Value
            : new Error(
                WarningErrorCodes.TooMany,
                ErrorKind.Limited,
                details: new Dictionary<string, object> { ["limit"] = limit });
    }
}

public sealed class TellAboutWrongWarning(IEventPublisher publisher) : IDomainEventHandler<WarningCalledWrong>
{
    public Task HandleAsync(WarningCalledWrong domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return publisher.PublishAsync(
            new WarningDoubted(domainEvent.HoleId, domainEvent.WarningId.Value, domainEvent.WarnedAt),
            domainEvent.HoleId.ToString());
    }
}
