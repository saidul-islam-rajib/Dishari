namespace Platform.Identity.Domain.Lessons;

public static class LessonErrorCodes
{
    public const string AnswersMissing = "lesson.answers_missing";
}

public sealed record LessonPageText(string Title, string Body);

public sealed record LessonPage(string Key, string Icon, IReadOnlyDictionary<string, LessonPageText> Texts);

public sealed record LessonQuestionText(string Question, IReadOnlyList<string> Answers, string Why);

public sealed record LessonQuestion(string Key, int Right, IReadOnlyDictionary<string, LessonQuestionText> Texts);

public sealed record Lesson(IReadOnlyList<LessonPage> Pages, IReadOnlyList<LessonQuestion> Questions)
{
    public IReadOnlyList<LessonQuestion> FindWrong(IReadOnlyDictionary<string, int> answers) =>
        [.. Questions.Where(question => !answers.TryGetValue(question.Key, out var answer) || answer != question.Right)];
}
