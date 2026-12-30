using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Lessons;

namespace Platform.Identity.Application.Lessons;

public interface ILessonBook
{
    Lesson Lesson { get; }
}

public sealed record AskedQuestionText(string Question, IReadOnlyList<string> Answers);

public sealed record AskedQuestion(string Key, IReadOnlyDictionary<string, AskedQuestionText> Texts);

public sealed record LessonView(IReadOnlyList<LessonPage> Pages, IReadOnlyList<AskedQuestion> Questions, int RightNeeded);

public sealed class LessonLimit(ILessonBook book, ISettings settings)
{
    public async Task<int> ReadAsync(CancellationToken cancellationToken) => Math.Min(
        book.Lesson.Questions.Count,
        (await settings.ReadAsync(cancellationToken)).WholeNumber(IdentitySettings.RightAnswers));
}

public sealed record ReadLesson : IQuery<LessonView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadLessonHandler(ILessonBook book, LessonLimit limit) : IRequestHandler<ReadLesson, LessonView>
{
    public async Task<Result<LessonView>> HandleAsync(ReadLesson request, CancellationToken cancellationToken) => new LessonView(
        book.Lesson.Pages,
        [
            .. book.Lesson.Questions.Select(question => new AskedQuestion(
                question.Key,
                question.Texts.ToDictionary(
                    text => text.Key, text => new AskedQuestionText(text.Value.Question, text.Value.Answers)))),
        ],
        await limit.ReadAsync(cancellationToken));
}

public sealed record WrongAnswer(string Question, IReadOnlyDictionary<string, string> Why);

public sealed record LessonResult(bool IsPassed, int Right, int RightNeeded, IReadOnlyList<WrongAnswer> Wrong);

public sealed record AnswerLesson(IReadOnlyDictionary<string, int>? Answers) : ICommand<LessonResult>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AnswerLessonHandler(ILessonBook book, LessonLimit limit, OwnRiderRoom room, TimeProvider clock)
    : IRequestHandler<AnswerLesson, LessonResult>
{
    public async Task<Result<LessonResult>> HandleAsync(AnswerLesson request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await room.FindAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<LessonResult>(found.Errors);
        }

        var questions = book.Lesson.Questions;

        if (request.Answers is not { } answers || !questions.All(question => answers.ContainsKey(question.Key)))
        {
            return new Error(LessonErrorCodes.AnswersMissing, ErrorKind.Invalid, "answers");
        }

        var wrong = book.Lesson.FindWrong(answers);
        var needed = await limit.ReadAsync(cancellationToken);
        var right = questions.Count - wrong.Count;

        if (right >= needed)
        {
            found.Value.PassLesson(clock.GetUtcNow());
        }

        return new LessonResult(
            right >= needed,
            right,
            needed,
            [
                .. wrong.Select(question => new WrongAnswer(
                    question.Key, question.Texts.ToDictionary(text => text.Key, text => text.Value.Why))),
            ]);
    }
}
