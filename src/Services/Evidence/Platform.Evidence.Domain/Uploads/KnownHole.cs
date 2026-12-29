namespace Platform.Evidence.Domain.Uploads;

public sealed class KnownHole(Guid holeId)
{
    public Guid HoleId { get; private set; } = holeId;

    public int Version { get; private set; }

    public bool Gone { get; private set; }

    public bool Learn(int version, bool active)
    {
        if (version <= Version)
        {
            return false;
        }

        Version = version;
        Gone = !active;
        return true;
    }
}
