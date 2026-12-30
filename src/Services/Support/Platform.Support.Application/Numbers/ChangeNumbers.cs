using System.Text.RegularExpressions;
using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Domain.Numbers;

namespace Platform.Support.Application.Numbers;

public sealed record SaveNumber : ICommand<NumberForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeNumbers);

    public Guid Id { get; init; }

    public NumberKind Kind { get; init; }

    public string? Office { get; init; }

    public string? Number { get; init; }

    public string? Source { get; init; }

    public OpenHours? Hours { get; init; }

    public int Place { get; init; }

    public IReadOnlyList<string?>? Roads { get; init; }

    public int Version { get; init; }

    public string? Reason { get; init; }

    public AuditSubject Audit => new("emergency_numbers.save", Id.ToString(), Reason);

    internal NumberDetails ToDetails() => new()
    {
        Kind = Kind,
        Office = Office!.Trim(),
        Number = Number!.Trim(),
        Source = Source!.Trim(),
        Hours = Hours,
        Place = Place,
        Roads = [.. (Roads ?? []).Select(road => road!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)],
    };
}

public sealed partial class SaveNumberValidator : AbstractValidator<SaveNumber>
{
    public const int LongestText = 200;

    public const int MostRoads = 200;

    private const int LastPlace = 1000;

    public SaveNumberValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Office).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Source).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Number).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(number => Callable().IsMatch(number!.Trim())).WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Place).InclusiveBetween(0, LastPlace).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Roads).Cascade(CascadeMode.Stop)
            .Must(roads => roads is null || roads.Count <= MostRoads).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(roads => roads is null || roads.All(road => !string.IsNullOrWhiteSpace(road)))
            .WithErrorCode(RequestErrorCodes.WrongFormat)
            .Must(roads => roads is null || roads.All(road => road!.Length <= LongestText)).WithErrorCode(RequestErrorCodes.TooLong)
            .Must((request, roads) => roads is not { Count: > 0 } || request.Kind == NumberKind.RoadOffice)
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Hours).Must(hours => hours is null || hours.From != hours.To)
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }

    [GeneratedRegex(@"^\+?[0-9]{3,15}$", RegexOptions.CultureInvariant)]
    private static partial Regex Callable();
}

public sealed class SaveNumberHandler(INumberStore numbers, ISettings settings, TimeProvider clock)
    : IRequestHandler<SaveNumber, NumberForTeam>
{
    public async Task<Result<NumberForTeam>> HandleAsync(SaveNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new CheckedNumberId(request.Id);
        var details = request.ToDetails();
        var known = await numbers.FindAsync(id, cancellationToken);

        if ((known?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (await numbers.IsKnownAsync(id, details.Kind, details.Number, cancellationToken))
        {
            return new Error(NumberErrorCodes.Known, ErrorKind.Conflict, "number");
        }

        if (known is null)
        {
            known = new CheckedNumber(id, details);
            numbers.Add(known);
        }
        else
        {
            known.Change(details);
        }

        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.CheckNumbersDays);
        return NumberForTeam.Of(known, days, clock.GetUtcNow());
    }
}

public sealed record CheckNumber(Guid Id, int Version, string? Reason) : ICommand<NumberForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeNumbers);

    public AuditSubject Audit => new("emergency_numbers.check", Id.ToString(), Reason);
}

public sealed class CheckNumberHandler(INumberStore numbers, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<CheckNumber, NumberForTeam>
{
    public async Task<Result<NumberForTeam>> HandleAsync(CheckNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await numbers.FindSameAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<NumberForTeam>(found.Errors);
        }

        var now = clock.GetUtcNow();
        found.Value.Check(user.AccountId!.Value, now);
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.CheckNumbersDays);
        return NumberForTeam.Of(found.Value, days, now);
    }
}

public sealed record RemoveNumber(Guid Id, int Version, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeNumbers);

    public AuditSubject Audit => new("emergency_numbers.remove", Id.ToString(), Reason);
}

public sealed class RemoveNumberHandler(INumberStore numbers) : IRequestHandler<RemoveNumber, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await numbers.FindSameAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        numbers.Remove(found.Value);
        return Unit.Value;
    }
}

internal static class NumberSearch
{
    public static async Task<Result<CheckedNumber>> FindSameAsync(
        this INumberStore numbers, Guid id, int version, CancellationToken cancellationToken) =>
        await numbers.FindAsync(new CheckedNumberId(id), cancellationToken) switch
        {
            null => new Error(NumberErrorCodes.Unknown, ErrorKind.NotFound, "id"),
            var number when number.Version != version => new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict),
            var number => number,
        };
}
