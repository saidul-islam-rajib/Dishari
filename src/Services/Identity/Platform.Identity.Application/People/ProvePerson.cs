using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.People;

public sealed record OwnPerson(string? Name, bool IsChecked, OwnPaper? NationalId);

public sealed class OwnProof(IPersonStore people, IPaperStore papers, IPaperCatalog catalog, IPersonalData personalData)
{
    public async Task<OwnPerson> ShowAsync(Guid accountId, CancellationToken cancellationToken) =>
        await people.FindAsync(accountId, cancellationToken) is { } person
            ? Show(person, await papers.ListAsync(accountId, cancellationToken))
            : new OwnPerson(null, IsChecked: false, null);

    public OwnPerson Show(Person person, IEnumerable<Paper> own)
    {
        ArgumentNullException.ThrowIfNull(person);
        Paper[] proofs = [.. own.Where(paper => paper.IsOf(catalog.Proof.Key, null) && paper.State != PaperState.Replaced)];
        return new OwnPerson(
            personalData.Reveal(person.NameContent),
            proofs.Any(paper => paper.State == PaperState.Accepted),
            proofs.OrderBy(paper => paper.GivenAt).ThenBy(paper => paper.Id.Value).LastOrDefault() is { } newest
                ? OwnPaper.Of(newest)
                : null);
    }
}

public sealed record ReadOwnPerson : IQuery<OwnPerson>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnPersonHandler(OwnProof proof, ICurrentUser user) : IRequestHandler<ReadOwnPerson, OwnPerson>
{
    public async Task<Result<OwnPerson>> HandleAsync(ReadOwnPerson request, CancellationToken cancellationToken) =>
        await proof.ShowAsync(user.AccountId!.Value, cancellationToken);
}

public sealed record ProvePerson : ICommand<OwnPerson>
{
    public static AccessRule Access => AccessRule.SignedIn;

    public Guid Id { get; init; }

    public string? Name { get; init; }

    public string? Number { get; init; }

    public IReadOnlyList<SidePicture?>? Pictures { get; init; }
}

public sealed class ProvePersonValidator : AbstractValidator<ProvePerson>
{
    public ProvePersonValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).HasPersonName();
        RuleFor(request => request.Pictures).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class ProvePersonHandler(
    IRiderStore riders,
    IPaperStore papers,
    IPaperCatalog catalog,
    PersonBook people,
    PaperTaker taker,
    OwnProof proof,
    ICurrentUser user) : IRequestHandler<ProvePerson, OwnPerson>
{
    public async Task<Result<OwnPerson>> HandleAsync(ProvePerson request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (user.PhoneNumber is null)
        {
            return new Error(RiderErrorCodes.NumberNeeded, ErrorKind.Conflict);
        }

        var accountId = user.AccountId!.Value;
        await riders.LockAsync(accountId, cancellationToken);
        var known = await papers.ListAsync(accountId, cancellationToken);
        var kind = catalog.Proof;
        var paper = new GivePaper { Id = request.Id, Kind = kind.Key, Number = request.Number, Pictures = request.Pictures };
        var taken = await taker.ReplaceAsync(
            paper, kind, null, new PaperKeeper(accountId, IsBeingChecked: true, IsWaiting: true), known, cancellationToken);

        if (!taken.Succeeded)
        {
            return Result.Failure<OwnPerson>(taken.Errors);
        }

        var person = await people.NameAsync(accountId, request.Name, cancellationToken);
        return person.Succeeded
            ? proof.Show(person.Value, known.Union([taken.Value]))
            : Result.Failure<OwnPerson>(person.Errors);
    }
}
