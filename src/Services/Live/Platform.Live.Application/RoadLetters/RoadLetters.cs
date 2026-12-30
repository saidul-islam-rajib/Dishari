using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.RoadLetters;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.RoadLetters;

public interface IRoadLetterStore
{
    Task<RoadLetter?> FindAsync(RoadLetterId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoadLetter>> ListAsync(Guid? after, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoadLetter>> ListAboutAsync(IReadOnlyCollection<Guid> holes, CancellationToken cancellationToken);

    void Add(RoadLetter letter);
}

public sealed record RoadLetterView(Guid Id, string Office, IReadOnlyList<Guid> Holes, DateTimeOffset SentAt)
{
    public static RoadLetterView From(RoadLetter letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        return new RoadLetterView(letter.Id.Value, letter.Office, letter.Holes, letter.SentAt);
    }
}

public sealed record SeriousHole(DangerView Hole, string? Road, RoadLetterView? LastLetter);

public sealed record ListSeriousHoles(Guid? After, int? Size) : IQuery<Page<SeriousHole>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListSeriousHolesValidator : AbstractValidator<ListSeriousHoles>
{
    public ListSeriousHolesValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListSeriousHolesHandler(
    IDangerStore dangers,
    DangerTypeReader types,
    DangerViewers viewers,
    IRoadStore roads,
    IRoadLetterStore letters,
    DangerRules rules,
    TimeProvider clock) : IRequestHandler<ListSeriousHoles, Page<SeriousHole>>
{
    public async Task<Result<Page<SeriousHole>>> HandleAsync(ListSeriousHoles request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var sized = (await types.ListAsync(cancellationToken))
            .Where(type => type.Definition.Sized)
            .Select(type => type.Definition.Key)
            .ToHashSet(StringComparer.Ordinal);
        var viewer = await viewers.CreateAsync(cancellationToken);
        var page = (await dangers.ListActiveAsync(clock.GetUtcNow(), cancellationToken))
            .Where(danger => sized.Contains(danger.Type))
            .Select(viewer.Show)
            .Where(hole => hole.Level == DangerLevel.Serious)
            .OrderByDescending(hole => hole.Id)
            .Where(hole => request.After is not { } after || hole.Id.CompareTo(after) < 0)
            .Take(size + 1)
            .ToPage(size);
        var names = new RoadNames(await roads.ListAsync(cancellationToken), rules.Limits.Roads.SameMetres);
        var about = await letters.ListAboutAsync([.. page.Items.Select(hole => hole.Id)], cancellationToken);
        return new Page<SeriousHole>(
            [
                .. page.Items.Select(hole => new SeriousHole(
                    hole,
                    names.Find(hole.Details.Place, hole.Details.Road, hole.Details.Height),
                    about.Where(letter => letter.Holes.Contains(hole.Id)).MaxBy(letter => letter.SentAt) is { } last
                        ? RoadLetterView.From(last)
                        : null)),
            ],
            page.HasMore);
    }
}

public sealed record ListRoadLetters(Guid? After, int? Size) : IQuery<Page<RoadLetterView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListRoadLettersValidator : AbstractValidator<ListRoadLetters>
{
    public ListRoadLettersValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListRoadLettersHandler(IRoadLetterStore letters) : IRequestHandler<ListRoadLetters, Page<RoadLetterView>>
{
    public async Task<Result<Page<RoadLetterView>>> HandleAsync(ListRoadLetters request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        return (await letters.ListAsync(request.After, size + 1, cancellationToken)).Select(RoadLetterView.From).ToPage(size);
    }
}

public sealed record KeepRoadLetter(Guid Id, string? Office, IReadOnlyList<Guid>? Holes, string? Reason)
    : ICommand<RoadLetterView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeDangers);

    public AuditSubject Audit => new("road_letters.keep", Id.ToString(), Reason);
}

public sealed class KeepRoadLetterValidator : AbstractValidator<KeepRoadLetter>
{
    public const int LongestOffice = 120;

    public KeepRoadLetterValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Office).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestOffice).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Holes).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(holes => holes!.Count <= PageSize.Maximum).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class KeepRoadLetterHandler(IRoadLetterStore letters, IDangerStore dangers, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<KeepRoadLetter, RoadLetterView>
{
    public async Task<Result<RoadLetterView>> HandleAsync(KeepRoadLetter request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new RoadLetterId(request.Id);
        var office = request.Office!.Trim();

        if (await letters.FindAsync(id, cancellationToken) is { } known)
        {
            return known.Says(office, request.Holes!)
                ? RoadLetterView.From(known)
                : new Error(RoadLetterErrorCodes.AlreadyThere, ErrorKind.Conflict, "id");
        }

        foreach (var hole in request.Holes!.Distinct())
        {
            if (hole == Guid.Empty || await dangers.FindAsync(new DangerId(hole), cancellationToken) is null)
            {
                return new Error(RoadLetterErrorCodes.UnknownHole, ErrorKind.NotFound, "holes");
            }
        }

        var letter = new RoadLetter(id, office, request.Holes!, user.AccountId!.Value, clock.GetUtcNow());
        letters.Add(letter);
        return RoadLetterView.From(letter);
    }
}
