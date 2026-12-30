using System.Reflection;
using System.Runtime.CompilerServices;
using Platform.Application;

namespace Platform.Architecture.Tests;

public sealed class AuditTests
{
    public static TheoryData<Type> AdminCommands =>
    [
        .. SourceProjects.Files.Keys
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetInterfaces().Any(IsCommand))
            .Where(type => ReadAccess(type).Permission is not null),
    ];

    [Theory]
    [MemberData(nameof(AdminCommands))]
    public void Every_admin_action_leaves_a_record(Type command) =>
        (command.IsAssignableTo(typeof(IAudited)) != command.IsAssignableTo(typeof(IReservesWork))).ShouldBeTrue();

    [Fact]
    public void Only_duty_and_taking_and_giving_back_work_leave_no_record() =>
        AdminCommands.Select(command => command.Data).Where(command => command.IsAssignableTo(typeof(IReservesWork)))
            .Select(command => command.Name)
            .ShouldBe(
                [
                    "TakeReview", "KeepReview", "GiveReviewBack", "TakePicture", "KeepPicture", "GivePictureBack",
                    "BeginDuty", "EndDuty",
                ],
                ignoreOrder: true);

    [Fact]
    public void Only_work_from_the_road_marks_in_pictures_emergencies_tickets_visits_papers_and_second_approvals_need_no_reason() =>
        AdminCommands.Select(command => command.Data).Where(command => command.IsAssignableTo(typeof(IAudited)))
            .Where(command => !((IAudited)RuntimeHelpers.GetUninitializedObject(command)).Audit.NeedsReason)
            .Select(command => command.Name)
            .ShouldBe(
                [
                    "SendRide", "AnswerFind", "SendVisit", "AddTrainingPicture", "MarkPicture", "ChangeGuideExample",
                    "TakeAlert", "NoteAlertCall", "CloseAlert", "StartPractice",
                    "AnswerTicket", "NoteTicketCall", "GiveTicket", "CloseTicket", "ChangeSupportName",
                    "FinishVisit",
                    "ApproveCompanyAccount", "AddBankList", "ApprovePayout", "ApproveRefund", "MatchRefund", "OpenPapers", "OpenPaperPicture", "AcceptPaper", "RefusePaper", "ApproveRider", "MarkWoman",
                    "AcceptWorkPhoto", "RefuseWorkPhoto",
                ],
                ignoreOrder: true);

    private static bool IsCommand(Type contract) =>
        contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(ICommand<>);

    private static AccessRule ReadAccess(Type command) =>
        (AccessRule)command.GetProperty("Access", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
}
