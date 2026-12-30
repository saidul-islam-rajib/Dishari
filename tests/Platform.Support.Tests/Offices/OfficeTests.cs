using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application.Access;
using Platform.Support.Application.Offices;
using Platform.Support.Domain.Offices;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Offices;

public sealed class OfficeTests(Containers containers)
{
    private const string Visits = "/office-visits";
    private const string TeamVisits = "/admin/office-visits";

    private static readonly DateTimeOffset _sunday = new(2027, 1, 10, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _day = new(2027, 1, 10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_booked_visit_shows_for_the_person_and_the_team()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        var office = await SaveAsync(staff);

        var shown = (await ReadAsync<IReadOnlyList<OpenOffice>>(rider, "/offices")).ShouldHaveSingleItem();
        (shown.Name, shown.Address, shown.Hours.Count).ShouldBe(("Invented office", "1 Invented Road", 1));
        var time = (await TimesAsync(rider, office.Id))[0];
        time.ShouldBe(At(9, 30));
        var booked = await DoAsync<OwnVisit>(rider, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, time, " My papers "));

        booked.ShouldBe((await ReadAsync<IReadOnlyList<OwnVisit>>(rider, Visits)).ShouldHaveSingleItem());
        (booked.Office, booked.About, booked.State, booked.CanChange).ShouldBe(("Invented office", "My papers", VisitState.Booked, true));
        var team = (await ReadAsync<IReadOnlyList<VisitForTeam>>(staff, $"{TeamVisits}?day=2027-01-10")).ShouldHaveSingleItem();
        (team.Number, team.About, team.StartsAt).ShouldBe((booked.Number, "My papers", time));
        (await ReadAsync<IReadOnlyList<VisitForTeam>>(staff, TeamVisits)).Count.ShouldBe(1);
        (await ReadAsync<IReadOnlyList<VisitForTeam>>(staff, $"{TeamVisits}?day=2027-01-11")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_whole_visits_in_opening_hours_on_open_days_are_offered()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        var office = await SaveAsync(staff, office => office with
        {
            Hours =
            [
                new OfficeHours(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(10, 45)),
                new OfficeHours(DayOfWeek.Sunday, new TimeOnly(14, 0), new TimeOnly(14, 30)),
                new OfficeHours(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(9, 30)),
            ],
            ClosedOn = [new DateOnly(2027, 1, 11)],
        });

        (await TimesAsync(rider, office.Id)).ShouldBe(
        [
            At(9, 30), At(10), At(14),
            At(9, days: 7), At(9, 30, 7), At(10, days: 7), At(14, days: 7),
            At(9, days: 8),
            At(9, days: 14), At(9, 30, 14), At(10, days: 14), At(14, days: 14),
        ]);

        foreach (var wrong in new[] { At(9), At(10, 30), At(10, 10), At(9, days: 1), At(9, days: 21), At(9, days: -7) })
        {
            (await CodesAsync(rider, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, wrong, null)))
                .ShouldBe([OfficeErrorCodes.TimeTaken]);
        }
    }

    [Fact]
    public async Task An_office_without_hours_is_not_offered()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        var office = await SaveAsync(staff, office => office with { Hours = [] });

        (await ReadAsync<IReadOnlyList<OpenOffice>>(rider, "/offices")).ShouldBeEmpty();
        (await TimesAsync(rider, office.Id)).ShouldBeEmpty();
        (await CodesAsync(rider, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null)))
            .ShouldBe([OfficeErrorCodes.TimeTaken]);
        (await CodesAsync(rider, Visits, new BookVisit(Guid.CreateVersion7(), Guid.NewGuid(), At(10), null)))
            .ShouldBe([OfficeErrorCodes.Unknown]);
        using var unknown = await rider.GetAsync($"/offices/{Guid.NewGuid()}/times", Token);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Of_two_people_at_once_only_one_gets_the_last_place()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        var office = await SaveAsync(staff);
        HttpClient[] riders = [.. Enumerable.Range(0, 4).Select(_ => app.SignIn())];

        var codes = await Task.WhenAll(riders.Select(
            rider => CodesAsync(rider, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null))));

        codes.Count(found => found.Length == 0).ShouldBe(1);
        codes.Where(found => found.Length > 0).ShouldAllBe(found => found.Single() == OfficeErrorCodes.TimeTaken);
        (await TimesAsync(riders[0], office.Id)).ShouldNotContain(At(10));
        await SaveAsync(staff, _ => office with { VisitsAtOnce = 2 }, office.Version);
        (await TimesAsync(riders[0], office.Id)).ShouldContain(At(10));
    }

    [Fact]
    public async Task A_person_changes_and_cancels_the_visit()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        using var other = app.SignIn();
        var office = await SaveAsync(staff);
        var ask = new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null);
        var booked = await DoAsync<OwnVisit>(rider, Visits, ask);

        (await DoAsync<OwnVisit>(rider, Visits, ask)).ShouldBe(booked);
        (await CodesAsync(other, Visits, ask)).ShouldBe([OfficeErrorCodes.UnknownVisit]);
        (await CodesAsync(rider, Visits, ask with { Id = Guid.CreateVersion7(), StartsAt = At(11) }))
            .ShouldBe([OfficeErrorCodes.TooManyVisits]);
        (await TimesAsync(rider, office.Id, booked.Id)).ShouldContain(At(10));
        (await TimesAsync(other, office.Id, booked.Id)).ShouldNotContain(At(10));

        (await CodesAsync(other, $"{Visits}/move", new MoveVisit(booked.Id, office.Id, At(11)))).ShouldBe([OfficeErrorCodes.UnknownVisit]);
        (await CodesAsync(rider, $"{Visits}/move", new MoveVisit(booked.Id, office.Id, At(23)))).ShouldBe([OfficeErrorCodes.TimeTaken]);
        (await DoAsync<OwnVisit>(rider, $"{Visits}/move", new MoveVisit(booked.Id, office.Id, At(11)))).StartsAt.ShouldBe(At(11));
        (await TimesAsync(other, office.Id)).ShouldContain(At(10));

        (await CodesAsync(other, $"{Visits}/cancel", new CancelVisit(booked.Id))).ShouldBe([OfficeErrorCodes.UnknownVisit]);
        (await DoAsync<OwnVisit>(rider, $"{Visits}/cancel", new CancelVisit(booked.Id))).State.ShouldBe(VisitState.Cancelled);
        (await DoAsync<OwnVisit>(rider, $"{Visits}/cancel", new CancelVisit(booked.Id))).CanChange.ShouldBeFalse();
        (await CodesAsync(rider, $"{Visits}/move", new MoveVisit(booked.Id, office.Id, At(12)))).ShouldBe([OfficeErrorCodes.VisitOver]);
        await DoAsync<OwnVisit>(rider, Visits, ask with { Id = Guid.CreateVersion7(), StartsAt = At(11) });
    }

    [Fact]
    public async Task The_office_cancels_with_a_reason_or_notes_who_came()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var first = app.SignIn();
        using var second = app.SignIn();
        var office = await SaveAsync(staff);
        var refused = await DoAsync<OwnVisit>(first, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null));
        var kept = await DoAsync<OwnVisit>(second, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(11), null));

        (await CodesAsync(staff, $"{TeamVisits}/cancel", new RefuseVisit(refused.Id, " "))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(staff, $"{TeamVisits}/cancel", new RefuseVisit(refused.Id, "Water in the office"))).ShouldBeEmpty();
        var told = (await ReadAsync<IReadOnlyList<OwnVisit>>(first, Visits)).Single();
        (told.State, told.Reason, told.CanChange).ShouldBe((VisitState.CancelledByOffice, "Water in the office", false));
        (await CodesAsync(staff, $"{TeamVisits}/finish", new FinishVisit(refused.Id, true))).ShouldBe([OfficeErrorCodes.VisitOver]);

        (await CodesAsync(staff, $"{TeamVisits}/finish", new FinishVisit(kept.Id, true))).ShouldBe([OfficeErrorCodes.NotYet]);
        app.Clock.Move(At(10, 40) - app.Clock.GetUtcNow());
        (await CodesAsync(staff, $"{TeamVisits}/finish", new FinishVisit(kept.Id, false))).ShouldBe([OfficeErrorCodes.NotYet]);
        (await CodesAsync(staff, $"{TeamVisits}/finish", new FinishVisit(kept.Id, true))).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromHours(1));
        (await CodesAsync(staff, $"{TeamVisits}/finish", new FinishVisit(kept.Id, false))).ShouldBeEmpty();
        (await ReadAsync<IReadOnlyList<OwnVisit>>(second, Visits)).Single().State.ShouldBe(VisitState.Missed);

        foreach (var (path, body) in new (string, object)[]
        {
            ("cancel", new RefuseVisit(Guid.NewGuid(), "Closed")), ("finish", new FinishVisit(Guid.NewGuid(), true)),
        })
        {
            (await CodesAsync(staff, $"{TeamVisits}/{path}", body)).ShouldBe([OfficeErrorCodes.UnknownVisit]);
        }
    }

    [Fact]
    public async Task New_hours_never_leave_a_booked_visit_outside()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        var office = await SaveAsync(staff);
        var visit = await DoAsync<OwnVisit>(rider, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null));

        (await SaveCodesAsync(staff, office with { ClosedOn = [_day] })).ShouldBe([OfficeErrorCodes.VisitsOutside]);
        (await SaveCodesAsync(staff, office with { Version = 7 })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        await DoAsync<OwnVisit>(rider, $"{Visits}/cancel", new CancelVisit(visit.Id));
        (await SaveCodesAsync(staff, office with { ClosedOn = [_day] })).ShouldBeEmpty();
        (await ReadAsync<IReadOnlyList<OfficeForTeam>>(staff, "/admin/offices")).Single().ClosedOn.ShouldBe([_day]);
    }

    [Fact]
    public async Task Wrong_offices_and_visits_are_refused()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn();
        using var guest = app.CreateClient();
        var good = Create();
        var nine = new TimeOnly(9, 0);
        var ten = new TimeOnly(10, 0);

        foreach (var wrong in new[]
        {
            good with { Id = Guid.Empty },
            good with { Name = " " },
            good with { Address = null },
            good with { Address = new string('a', 201) },
            good with { VisitsAtOnce = 0 },
            good with { Hours = [new OfficeHours(DayOfWeek.Sunday, ten, nine)] },
            good with { Hours = [new OfficeHours(DayOfWeek.Sunday, nine, ten), new OfficeHours(DayOfWeek.Sunday, nine.AddMinutes(30), ten)] },
            good with { Hours = [.. Enumerable.Repeat(new OfficeHours(DayOfWeek.Sunday, nine, ten), 29)] },
            good with { ClosedOn = [.. Enumerable.Range(0, 367).Select(_day.AddDays)] },
        })
        {
            (await SaveCodesAsync(staff, wrong)).ShouldHaveSingleItem();
        }

        (await CodesAsync(rider, Visits, new BookVisit(Guid.Empty, Guid.Empty, null, new string('a', 501)))).Length.ShouldBe(4);
        (await CodesAsync(rider, $"{Visits}/move", new MoveVisit(Guid.NewGuid(), Guid.Empty, null))).Length.ShouldBe(2);
        using var refused = await rider.GetAsync(TeamVisits, Token);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var unknown = await guest.GetAsync(Visits, Token);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Old_visits_and_those_of_a_closed_account_are_deleted()
    {
        await using var app = Start();
        using var staff = SignInStaff(app);
        using var stays = app.SignIn();
        using var leaves = app.CreateClient();
        var account = app.SignedIn.Add(leaves, []);
        var office = await SaveAsync(staff);
        await DoAsync<OwnVisit>(stays, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(10), null));
        await DoAsync<OwnVisit>(leaves, Visits, new BookVisit(Guid.CreateVersion7(), office.Id, At(11), null));

        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IOfficeStore>().ForgetAccountAsync(account, Token);
            return true;
        });
        (await CountAsync(app)).ShouldBe(1);
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(1);
        app.Clock.Move(TimeSpan.FromDays(200));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(0);
    }

    private SupportApp Start()
    {
        var app = new SupportApp(containers);
        app.Clock.Move(_sunday - app.Clock.GetUtcNow());
        return app;
    }

    private static HttpClient SignInStaff(SupportApp app) => app.SignIn(Permissions.ChangeOffices, Permissions.ManageVisits);

    private static DateTimeOffset At(int hour, int minute = 0, int days = 0) =>
        new DateTimeOffset(_day.AddDays(days).ToDateTime(new TimeOnly(hour, minute)), TimeSpan.FromHours(6)).ToUniversalTime();

    private static SaveOffice Create() => new()
    {
        Id = Guid.CreateVersion7(),
        Name = " Invented office ",
        Address = "1 Invented Road",
        Hours = [new OfficeHours(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(13, 0))],
        VisitsAtOnce = 1,
        Reason = "New office",
    };

    private static async Task<SaveOffice> SaveAsync(
        HttpClient staff, Func<SaveOffice, SaveOffice>? change = null, int version = 0)
    {
        var office = (change?.Invoke(Create()) ?? Create()) with { Version = version };
        (await SaveCodesAsync(staff, office)).ShouldBeEmpty();
        return office with { Version = version + 1 };
    }

    private static async Task<string[]> SaveCodesAsync(HttpClient staff, SaveOffice office)
    {
        using var answer = await staff.PutAsJsonAsync("/admin/offices", office, Responses.Format, Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static Task<IReadOnlyList<DateTimeOffset>> TimesAsync(HttpClient rider, Guid office, Guid? except = null) =>
        ReadAsync<IReadOnlyList<DateTimeOffset>>(rider, $"/offices/{office}/times{(except is null ? string.Empty : $"?except={except}")}");

    private static async Task<T> ReadAsync<T>(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<T>(path, Responses.Format, Token))!;

    private static async Task<T> DoAsync<T>(HttpClient client, string path, object body)
    {
        using var answer = await client.PostAsJsonAsync(path, body, Responses.Format, Token);
        return await answer.ReadAsync<T>();
    }

    private static async Task<string[]> CodesAsync(HttpClient client, string path, object body)
    {
        using var answer = await client.PostAsJsonAsync(path, body, Responses.Format, Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static Task<int> CountAsync(SupportApp app) => app.UseAsync(
        services => services.GetRequiredService<SupportContext>().Set<OfficeVisit>().CountAsync(Token));

    private static Task<bool> CleanAsync(SupportApp app) => app.UseAsync(async services =>
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(Token);
        }

        return true;
    });
}
