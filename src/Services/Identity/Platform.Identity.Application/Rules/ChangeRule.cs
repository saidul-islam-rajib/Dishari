using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Rules;

public sealed record ChangePaperRule : ICommand<CurrentNeeds>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRules);

    public string? Vehicle { get; init; }

    public int Seats { get; init; }

    public bool IsOffered { get; init; }

    public IReadOnlyList<PaperNeed?>? Papers { get; init; }

    public int Version { get; init; }

    public string? Reason { get; init; }

    public AuditSubject Audit => new("paper_rules.change", Vehicle ?? string.Empty, Reason);
}

public sealed class ChangePaperRuleValidator : AbstractValidator<ChangePaperRule>
{
    public const int MostSeats = 60;

    public ChangePaperRuleValidator(IPaperCatalog catalog)
    {
        RuleFor(request => request.Vehicle)
            .Must(vehicle => catalog.Vehicles.Any(known => known.Vehicle == vehicle)).WithErrorCode(RuleErrorCodes.UnknownVehicle);
        RuleFor(request => request.Seats).InclusiveBetween(1, MostSeats).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Papers).Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode(RequestErrorCodes.Required)
            .Must(papers => papers!.All(need => catalog.Find(need?.Paper) is not null)).WithErrorCode(RuleErrorCodes.UnknownPaper)
            .Must(papers => papers!.Select(need => need!.Paper).Distinct().Count() == papers!.Count)
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class ChangePaperRuleHandler(IRuleStore rules, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<ChangePaperRule, CurrentNeeds>
{
    public async Task<Result<CurrentNeeds>> HandleAsync(ChangePaperRule request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var needs = new VehicleNeeds(request.Vehicle!, request.Seats, request.IsOffered, [.. request.Papers!.Select(need => need!)]);
        var rule = await rules.FindAsync(needs.Vehicle, cancellationToken);

        if ((rule?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        if (rule is null)
        {
            rule = new VehicleRule(new VehicleRuleId(identifiers.Next()), needs, clock.GetUtcNow());
            rules.Add(rule);
        }
        else
        {
            rule.Change(needs, clock.GetUtcNow());
        }

        return new CurrentNeeds(rule.ToNeeds(), rule.Version);
    }
}
