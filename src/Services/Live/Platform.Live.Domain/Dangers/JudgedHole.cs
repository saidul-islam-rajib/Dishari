namespace Platform.Live.Domain.Dangers;

public sealed class JudgedHole(DangerId id)
{
    public DangerId Id { get; private set; } = id;

    public int Number { get; private set; }

    public bool Learn(int number)
    {
        if (number <= Number)
        {
            return false;
        }

        Number = number;
        return true;
    }
}
