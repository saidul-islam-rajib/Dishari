using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;

namespace Platform.Identity.Application.People;

public interface IPersonStore
{
    Task<Person?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Person>> ListAsync(IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(Person person);
}

public static class PersonName
{
    public const int Longest = 120;

    public static void HasPersonName<T>(this IRuleBuilderInitial<T, string?> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(Longest).WithErrorCode(RequestErrorCodes.TooLong)
        .Must(name => name!.Any(char.IsLetter)).WithErrorCode(RequestErrorCodes.WrongFormat);
}

public sealed class PersonBook(IPersonStore people, IPaperStore papers, IPaperCatalog catalog, IPersonalData personalData)
{
    public async Task<Result<Person>> NameAsync(Guid accountId, string? text, CancellationToken cancellationToken)
    {
        var name = PlainText.Clean(text);

        if (await people.FindAsync(accountId, cancellationToken) is not { } known)
        {
            var person = new Person(new PersonId(accountId), personalData.Protect(name));
            people.Add(person);
            return person;
        }

        if (personalData.Reveal(known.NameContent) == name)
        {
            return known;
        }

        if ((await papers.ListAsync(accountId, cancellationToken)).Any(IsProof))
        {
            return new Error(PersonErrorCodes.NameFixed, ErrorKind.Conflict, "name");
        }

        known.Rename(personalData.Protect(name));
        return known;
    }

    private bool IsProof(Paper paper) =>
        paper.Kind == catalog.Proof.Key && paper.State is (PaperState.Waiting or PaperState.Accepted);
}
