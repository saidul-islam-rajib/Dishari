using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Safety;

public sealed record SafetyLine(bool IsOpen, string? Number, DateTimeOffset? Until);

public sealed record ReadSafetyLine(Guid TripId) : IQuery<SafetyLine>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadSafetyLineHandler(IRideFacts rides, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadSafetyLine, SafetyLine>
{
    public async Task<Result<SafetyLine>> HandleAsync(ReadSafetyLine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var asked = await rides.AskAsync(request.TripId, user.AccountId!.Value, cancellationToken);

        if (!asked.IsKnown)
        {
            return new Error(TicketErrorCodes.UnknownRide, ErrorKind.NotFound, "tripId");
        }

        var values = await settings.ReadAsync(cancellationToken);
        var until = asked.Facts?.EndedAt?.AddMinutes(values.WholeNumber(SupportSettings.SafetyLineMinutes));
        var isOpen = until is null || clock.GetUtcNow() < until;
        var number = values.Text(SupportSettings.SafetyLineNumber);
        return new SafetyLine(isOpen, isOpen && number.Length > 0 ? number : null, until);
    }
}
