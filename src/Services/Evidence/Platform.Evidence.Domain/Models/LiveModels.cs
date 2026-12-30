using Platform.Domain;

namespace Platform.Evidence.Domain.Models;

public enum LiveStep
{
    WentLive,
    Returned,
    Stopped,
}

public sealed class LiveChange(Guid id, int order, LiveStep step, int? number, Guid by, DateTimeOffset at)
{
    public Guid Id { get; private set; } = id;

    public int Order { get; private set; } = order;

    public LiveStep Step { get; private set; } = step;

    public int? Number { get; private set; } = number;

    public Guid By { get; private set; } = by;

    public DateTimeOffset At { get; private set; } = at;
}

public sealed class LiveModels
{
    private readonly Stack<int?> _numbers = new();

    public LiveModels(IEnumerable<LiveChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        foreach (var change in changes.OrderBy(change => change.Order))
        {
            Order = change.Order;

            if (change.Step == LiveStep.Returned)
            {
                _numbers.Pop();
            }
            else
            {
                _numbers.Push(change.Number);
            }
        }
    }

    public int Order { get; private set; }

    public int? Now => _numbers.TryPeek(out var number) ? number : null;

    public bool CanReturn => _numbers.Count > 0;

    public int? Before => _numbers.Skip(1).FirstOrDefault();

    public Result<LiveChange> PutLive(int number, ChangeOf by) => number == Now
        ? new Error(ModelErrorCodes.AlreadyLive, ErrorKind.Conflict, "number")
        : Next(LiveStep.WentLive, number, by);

    public Result<LiveChange> Return(ChangeOf by) => CanReturn
        ? Next(LiveStep.Returned, Before, by)
        : new Error(ModelErrorCodes.NothingBefore, ErrorKind.Conflict);

    public Result<LiveChange> Stop(ChangeOf by) => Now is null
        ? new Error(ModelErrorCodes.NoneLive, ErrorKind.Conflict)
        : Next(LiveStep.Stopped, null, by);

    private LiveChange Next(LiveStep step, int? number, ChangeOf by)
    {
        ArgumentNullException.ThrowIfNull(by);
        return new LiveChange(by.Id, Order + 1, step, number, by.AccountId, by.At);
    }
}

public sealed record ChangeOf(Guid Id, Guid AccountId, DateTimeOffset At);
