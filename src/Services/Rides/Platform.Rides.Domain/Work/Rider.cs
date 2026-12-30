using Platform.Dangers;
using Platform.Domain;

namespace Platform.Rides.Domain.Work;

public readonly record struct RiderId(Guid Value) : IEntityId<RiderId>
{
    public static RiderId From(Guid value) => new(value);
}

public sealed record RiderStanding(bool MayRide, string? Vehicle, int Seats, DateOnly? GoodUntil, bool? IsWoman, int Version)
{
    public static RiderStanding None { get; } = new(false, null, 0, null, null, 0);

    public bool AllowsOn(DateOnly day) => MayRide && Vehicle is not null && (GoodUntil is null || day <= GoodUntil);
}

public sealed record WorkChoices(bool TakesRides = true, bool TakesSaver = true, bool OnlyWomen = false);

public sealed record WayHome(Place? Goal, DateOnly Day, int Used)
{
    private const double WholePercent = 100;

    public int UsedOn(DateOnly day) => day == Day ? Used : 0;

    public WayHome WithoutGoal() => this with { Goal = null };

    public bool IsOnTheWay(Place pickup, Place goal, int nearerPercent)
    {
        ArgumentNullException.ThrowIfNull(pickup);
        ArgumentNullException.ThrowIfNull(goal);
        return Goal is null || goal.MetresTo(Goal) <= pickup.MetresTo(Goal) * (WholePercent - nearerPercent) / WholePercent;
    }
}

public sealed record WorkLimits(TimeSpan Warn, TimeSpan Most, TimeSpan Rest);

public enum WorkState
{
    NotAllowed,
    Offline,
    Online,
    RestSoon,
    MustRest,
}

public sealed class Rider : AggregateRoot<RiderId>
{
    public Rider(RiderId id)
        : base(id)
    {
    }

    private Rider()
    {
    }

    public RiderStanding Standing { get; private set; } = RiderStanding.None;

    public WorkChoices Choices { get; private set; } = new();

    public WayHome? Home { get; private set; }

    public bool IsOnline { get; private set; }

    public Guid? PhoneSession { get; private set; }

    public DateTimeOffset? OnlineSince { get; private set; }

    public DateTimeOffset? SeenAt { get; private set; }

    public DateTimeOffset? OfflineSince { get; private set; }

    public TimeSpan WorkedBefore { get; private set; }

    public int Trips { get; private set; }

    public long Metres { get; private set; }

    public int Version { get; private set; } = 1;

    public void Learn(RiderStanding standing, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(standing);

        if (standing.Version <= Standing.Version)
        {
            return;
        }

        Standing = standing;

        if (standing.IsWoman != true && Choices.OnlyWomen)
        {
            Choices = Choices with { OnlyWomen = false };
        }

        if (!standing.MayRide)
        {
            GoOffline(now);
        }

        Version++;
    }

    public WorkState StateAt(DateTimeOffset now, DateOnly today, WorkLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (!Standing.AllowsOn(today))
        {
            return WorkState.NotAllowed;
        }

        var worked = WorkedAt(now, limits);
        return worked >= limits.Most ? WorkState.MustRest
            : !IsOnline ? WorkState.Offline
            : worked >= limits.Warn ? WorkState.RestSoon
            : WorkState.Online;
    }

    public TimeSpan WorkedAt(DateTimeOffset now, WorkLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        return IsOnline ? WorkedBefore + (now - OnlineSince!.Value)
            : OfflineSince is { } since && now - since >= limits.Rest ? TimeSpan.Zero
            : WorkedBefore;
    }

    public DateTimeOffset? RestsUntil(WorkLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        return OfflineSince + limits.Rest;
    }

    public void GoOnline(Guid? session, DateTimeOffset now, WorkLimits limits)
    {
        if (!IsOnline)
        {
            WorkedBefore = WorkedAt(now, limits);
            OnlineSince = now;
            OfflineSince = null;
            IsOnline = true;
        }

        PhoneSession = session;
        SeenAt = now;
        Version++;
    }

    public void See(DateTimeOffset now)
    {
        SeenAt = now;
        Version++;
    }

    public void GoOffline(DateTimeOffset at)
    {
        if (!IsOnline)
        {
            return;
        }

        WorkedBefore += at > OnlineSince!.Value ? at - OnlineSince.Value : TimeSpan.Zero;
        OnlineSince = null;
        OfflineSince = at;
        IsOnline = false;
        PhoneSession = null;
        Home = Home?.WithoutGoal();
        Version++;
    }

    public void Choose(WorkChoices choices)
    {
        Choices = choices;
        Version++;
    }

    public void HeadHome(Place? goal, DateOnly today)
    {
        Home = new WayHome(goal, today, Home?.UsedOn(today) ?? 0);
        Version++;
    }

    public void CountTripHome(DateOnly today)
    {
        if (Home is { Goal: not null } home)
        {
            Home = new WayHome(home.Goal, today, home.UsedOn(today) + 1);
            Version++;
        }
    }
}
