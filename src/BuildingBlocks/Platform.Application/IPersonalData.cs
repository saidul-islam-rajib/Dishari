namespace Platform.Application;

public interface IPersonalData
{
    byte[] Protect(string text);

    string Reveal(byte[] content);

    byte[] ProtectBytes(ReadOnlySpan<byte> plain);

    byte[] RevealBytes(byte[] content);

    byte[] Index(string text);
}
