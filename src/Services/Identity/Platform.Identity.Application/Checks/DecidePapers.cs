using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Checks;

public sealed record FoundPaper(Person Person, Paper Paper, IReadOnlyList<Paper> All);

public sealed class PaperDesk(CheckDesk desk, IPaperStore papers)
{
    public async Task<Result<FoundPaper>> FindAsync(Guid accountId, Guid id, CancellationToken cancellationToken)
    {
        var person = await desk.FindAsync(accountId, cancellationToken);

        if (!person.Succeeded)
        {
            return Result.Failure<FoundPaper>(person.Errors);
        }

        var all = await papers.ListAsync(accountId, cancellationToken);
        return all.SingleOrDefault(paper => paper.Id.Value == id) switch
        {
            null => new Error(PaperErrorCodes.Unknown, ErrorKind.NotFound, "id"),
            { State: not PaperState.Waiting } => new Error(PaperErrorCodes.Decided, ErrorKind.Conflict),
            var paper => new FoundPaper(person.Value, paper, all),
        };
    }
}

public sealed record AcceptPaper(Guid AccountId, Guid Id, DateOnly? LastDay) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("papers.accept", $"{AccountId} {Id}", null) { NeedsReason = false };
}

public sealed class AcceptPaperHandler(
    CheckDesk desk, PaperDesk found, IPaperStore papers, IPaperCatalog catalog, LocalCalendar calendar, TimeProvider clock)
    : IRequestHandler<AcceptPaper, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(AcceptPaper request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var asked = await found.FindAsync(request.AccountId, request.Id, cancellationToken);

        if (!asked.Succeeded)
        {
            return Result.Failure<PersonForTeam>(asked.Errors);
        }

        var (person, paper, all) = asked.Value;
        var kind = catalog.Find(paper.Kind);
        var lastDay = kind?.HasLastDay == true ? request.LastDay ?? paper.LastDay : null;

        if (lastDay < clock.GetDate(calendar.Zone))
        {
            return new Error(PaperErrorCodes.Ended, ErrorKind.Invalid, "lastDay");
        }

        if (kind?.OneAccount == true
            && await papers.IsAcceptedElsewhereAsync(paper.Kind, paper.NumberIndex!, paper.AccountId, cancellationToken))
        {
            return new Error(PaperErrorCodes.HeldElsewhere, ErrorKind.Conflict);
        }

        var now = clock.GetUtcNow();

        foreach (var old in all.Where(old => old.State == PaperState.Accepted && old.IsOf(paper.Kind, paper.VehicleId)))
        {
            old.Replace(now);
        }

        paper.Accept(lastDay, kind?.OneAccount == true, desk.MemberId, now);
        return await desk.ShowAsync(person, cancellationToken);
    }
}

public sealed record RefusePaper(Guid AccountId, Guid Id, string? Refusal, string? Note) : ICommand<PersonForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);

    public AuditSubject Audit => new("papers.refuse", $"{AccountId} {Id}", Refusal) { NeedsReason = false };
}

public sealed class RefusePaperValidator : AbstractValidator<RefusePaper>
{
    public const int LongestNote = 300;

    public RefusePaperValidator(IPaperCatalog catalog)
    {
        RuleFor(request => request.Refusal)
            .Must(reason => catalog.Refusals.Any(known => known.Key == reason)).WithErrorCode(RuleErrorCodes.UnknownRefusal);
        RuleFor(request => request.Note).Cascade(CascadeMode.Stop)
            .MaximumLength(LongestNote).WithErrorCode(RequestErrorCodes.TooLong)
            .Must((request, note) => !string.IsNullOrWhiteSpace(note)
                || catalog.Refusals.All(known => known.Key != request.Refusal || !known.NeedsNote))
            .WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class RefusePaperHandler(CheckDesk desk, PaperDesk found, TimeProvider clock)
    : IRequestHandler<RefusePaper, PersonForTeam>
{
    public async Task<Result<PersonForTeam>> HandleAsync(RefusePaper request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var asked = await found.FindAsync(request.AccountId, request.Id, cancellationToken);

        if (!asked.Succeeded)
        {
            return Result.Failure<PersonForTeam>(asked.Errors);
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        asked.Value.Paper.Refuse(new PaperRefusal(request.Refusal!, note), desk.MemberId, clock.GetUtcNow());
        return await desk.ShowAsync(asked.Value.Person, cancellationToken);
    }
}
