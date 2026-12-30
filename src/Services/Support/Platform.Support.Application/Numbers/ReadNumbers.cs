using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Domain.Numbers;

namespace Platform.Support.Application.Numbers;

public sealed record EmergencyNumber(
    Guid Id, NumberKind Kind, string Office, string Number, OpenHours? Hours, DateTimeOffset CheckedAt, IReadOnlyList<string> Roads);

public sealed record NumberForTeam(
    Guid Id,
    NumberKind Kind,
    string Office,
    string Number,
    string Source,
    OpenHours? Hours,
    int Place,
    IReadOnlyList<string> Roads,
    DateTimeOffset? CheckedAt,
    bool NeedsCheck,
    int Version)
{
    internal static NumberForTeam Of(CheckedNumber number, int days, DateTimeOffset now) => new(
        number.Id.Value,
        number.Kind,
        number.Office,
        number.Number,
        number.Source,
        number.Hours,
        number.Place,
        number.Roads,
        number.CheckedAt,
        number.NeedsCheck(days, now),
        number.Version);
}

public sealed record ReadNumbers : IQuery<IReadOnlyList<EmergencyNumber>>
{
    public static AccessRule Access { get; } = AccessRule.Anyone;
}

public sealed class ReadNumbersHandler(INumberStore numbers) : IRequestHandler<ReadNumbers, IReadOnlyList<EmergencyNumber>>
{
    public async Task<Result<IReadOnlyList<EmergencyNumber>>> HandleAsync(ReadNumbers request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<EmergencyNumber>>(
        [
            .. (await numbers.ListAsync(cancellationToken)).Select(Show).OfType<EmergencyNumber>(),
        ]);

    private static EmergencyNumber? Show(CheckedNumber number) => number.CheckedAt is { } checkedAt
        ? new EmergencyNumber(number.Id.Value, number.Kind, number.Office, number.Number, number.Hours, checkedAt, number.Roads)
        : null;
}

public sealed record ListNumbers : IQuery<IReadOnlyList<NumberForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewNumbers);
}

public sealed class ListNumbersHandler(INumberStore numbers, ISettings settings, TimeProvider clock)
    : IRequestHandler<ListNumbers, IReadOnlyList<NumberForTeam>>
{
    public async Task<Result<IReadOnlyList<NumberForTeam>>> HandleAsync(ListNumbers request, CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.CheckNumbersDays);
        var now = clock.GetUtcNow();
        return Result.Success<IReadOnlyList<NumberForTeam>>(
            [.. (await numbers.ListAsync(cancellationToken)).Select(number => NumberForTeam.Of(number, days, now))]);
    }
}
