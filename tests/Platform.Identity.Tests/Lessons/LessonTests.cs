using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application;
using Platform.Identity.Application.Lessons;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Lessons;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Lessons;

public sealed class LessonTests(Containers containers)
{
    internal const string Path = "/rider/lesson";

    [Fact]
    public async Task Four_right_answers_of_five_pass_and_the_wrong_one_is_explained()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await RiderTests.OpenAsync(app);
        (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!.HasPassedLesson.ShouldBeFalse();

        var result = await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app, wrong: 1)));

        (result.IsPassed, result.Right, result.RightNeeded).ShouldBe((true, 4, 4));
        result.Wrong.ShouldHaveSingleItem().Why["en"].ShouldNotBeEmpty();
        (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!.HasPassedLesson.ShouldBeTrue();
    }

    [Fact]
    public async Task Too_few_right_answers_do_not_pass_and_it_can_be_tried_again()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await RiderTests.OpenAsync(app);

        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app, wrong: 2)))).IsPassed.ShouldBeFalse();
        (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!.HasPassedLesson.ShouldBeFalse();
        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app)))).Wrong.ShouldBeEmpty();
        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app, wrong: 5)))).IsPassed.ShouldBeFalse();
        (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!.HasPassedLesson.ShouldBeTrue();
    }

    [Fact]
    public async Task A_missing_answer_is_asked_for_and_an_unknown_question_changes_nothing()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await RiderTests.OpenAsync(app);
        using var customer = app.SignIn();
        var answers = Answers(app);

        (await rider.TryAsync(Path, new AnswerLesson(null))).ShouldBe([LessonErrorCodes.AnswersMissing]);
        (await rider.TryAsync(Path, new AnswerLesson(answers.Skip(1).ToDictionary()))).ShouldBe([LessonErrorCodes.AnswersMissing]);
        (await customer.TryAsync(Path, new AnswerLesson(answers))).ShouldBe([RiderErrorCodes.Unknown]);
        answers["unknown"] = 1;
        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(answers))).Right.ShouldBe(5);
    }

    [Fact]
    public async Task The_right_answers_never_leave_with_the_questions()
    {
        await using var app = new IdentityApp(containers);
        using var rider = app.SignIn();
        using var guest = app.CreateClient();

        var text = (await rider.SeeAsync<JsonElement>(Path)).GetProperty("questions").GetRawText();

        text.ShouldNotContain("\"right\"");
        text.ShouldNotContain("\"why\"");
        (await guest.TrySeeAsync(Path)).ShouldBe([RequestErrorCodes.SignInRequired]);
    }

    [Fact]
    public async Task More_right_answers_than_questions_means_all_of_them()
    {
        await using var app = new IdentityApp(containers);
        await app.SetAsync(IdentitySettings.RightAnswers, "20");
        using var rider = await RiderTests.OpenAsync(app);

        (await rider.SeeAsync<LessonView>(Path)).RightNeeded.ShouldBe(5);
        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app, wrong: 1)))).IsPassed.ShouldBeFalse();
        (await rider.DoAsync<LessonResult>(Path, new AnswerLesson(Answers(app)))).IsPassed.ShouldBeTrue();
    }

    [Fact]
    public async Task The_lesson_in_the_file_is_complete()
    {
        await using var app = new IdentityApp(containers);
        var lesson = app.Services.GetRequiredService<ILessonBook>().Lesson;

        lesson.Pages.Select(page => page.Key).ShouldBeUnique();
        lesson.Questions.Select(question => question.Key).ShouldBeUnique();
        lesson.Questions.SelectMany(question => question.Texts.Values.Select(text => (question.Right, text.Answers.Count)))
            .ShouldAllBe(pair => pair.Right >= 0 && pair.Right < pair.Count);
        lesson.Questions.Select(question => question.Right).Distinct().Count().ShouldBeGreaterThan(1);
    }

    internal static Dictionary<string, int> Answers(IdentityApp app, int wrong = 0) =>
        app.Services.GetRequiredService<ILessonBook>().Lesson.Questions
            .Select((question, index) => (question.Key, Answer: index < wrong ? question.Right + 1 : question.Right))
            .ToDictionary(pair => pair.Key, pair => pair.Answer);
}
