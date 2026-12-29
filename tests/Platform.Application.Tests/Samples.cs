using FluentValidation;
using Platform.Domain;

namespace Platform.Application.Tests;

internal sealed record SaveNote(string? Title, int Size) : ICommand<string>
{
    public const string Permission = "notes.save";

    public static AccessRule Access => AccessRule.WithPermission(Permission);
}

internal sealed record CountTry(bool Fails) : ICommand<Unit>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

internal sealed record ReadNotes : IQuery<int>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

internal sealed class SaveNoteValidator : AbstractValidator<SaveNote>
{
    public SaveNoteValidator()
    {
        RuleFor(command => command.Title).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(command => command.Title).MaximumLength(5).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(command => command.Size).InclusiveBetween(1, 9).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

internal sealed class Notebook
{
    public List<string> Saved { get; } = [];

    public Func<CancellationToken, Result<string>>? Respond { get; set; }
}

internal sealed class SaveNoteHandler(Notebook notebook) : IRequestHandler<SaveNote, string>
{
    public Task<Result<string>> HandleAsync(SaveNote request, CancellationToken cancellationToken)
    {
        notebook.Saved.Add(request.Title!);
        return Task.FromResult(notebook.Respond?.Invoke(cancellationToken) ?? request.Title!);
    }
}

internal sealed class CountTryHandler(Notebook notebook) : IRequestHandler<CountTry, Unit>
{
    public const string Wrong = "sample.wrong";

    public Task<Result<Unit>> HandleAsync(CountTry request, CancellationToken cancellationToken)
    {
        notebook.Saved.Add("try");
        return Task.FromResult(request.Fails ? new Error(Wrong, ErrorKind.Invalid) : Result.Success(Unit.Value));
    }
}

internal sealed class ReadNotesHandler(Notebook notebook) : IRequestHandler<ReadNotes, int>
{
    public Task<Result<int>> HandleAsync(ReadNotes request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(notebook.Saved.Count));
}

internal sealed class NotebookUnitOfWork(Notebook notebook) : IUnitOfWork
{
    public int Transactions { get; private set; }

    public async Task<Result<TResponse>> ExecuteAsync<TResponse>(
        Func<CancellationToken, Task<Result<TResponse>>> work,
        bool keepChangesOnFailure,
        CancellationToken cancellationToken)
    {
        Transactions++;
        var before = notebook.Saved.Count;
        var completed = false;

        try
        {
            var result = await work(cancellationToken);
            completed = result.Succeeded || keepChangesOnFailure;
            return result;
        }
        finally
        {
            if (!completed)
            {
                notebook.Saved.RemoveRange(before, notebook.Saved.Count - before);
            }
        }
    }
}
