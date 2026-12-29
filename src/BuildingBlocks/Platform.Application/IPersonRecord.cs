using System.Collections;

namespace Platform.Application;

public interface IPersonRecord;

public static class PersonRecords
{
    public static int CountIn(object? value) => value switch
    {
        IPersonRecord => 1,
        IHoldsItems holder => CountIn(holder.Items),
        IEnumerable items and not string => items.OfType<IPersonRecord>().Count(),
        _ => 0,
    };
}
