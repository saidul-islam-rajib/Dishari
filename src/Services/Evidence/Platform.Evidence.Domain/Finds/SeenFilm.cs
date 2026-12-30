namespace Platform.Evidence.Domain.Finds;

public sealed record SeenBox(double Left, double Top, double Width, double Height)
{
    public double MiddleX => Left + (Width / 2);

    public double MiddleY => Top + (Height / 2);

    public double SharedWith(SeenBox other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var width = Math.Min(Left + Width, other.Left + other.Width) - Math.Max(Left, other.Left);
        var height = Math.Min(Top + Height, other.Top + other.Height) - Math.Max(Top, other.Top);
        var shared = Math.Max(width, 0) * Math.Max(height, 0);
        var together = (Width * Height) + (other.Width * other.Height) - shared;
        return together > 0 ? shared / together : 0;
    }

    public bool IsCut(double edge) => Left <= edge || Left + Width >= 1 - edge || Top + Height >= 1 - edge;
}

public sealed record SeenFind(string Type, double Certainty, SeenBox Box);

public sealed record SeenLook(long AtMs, IReadOnlyList<SeenFind> Finds);

public sealed record SeenFilm(int Width, int Height, IReadOnlyList<SeenLook> Looks);
