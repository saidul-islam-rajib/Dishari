using System.Net;
using System.Net.Sockets;

namespace Platform.AppHost;

public static class PortCheck
{
    public static bool IsFree(int port)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    public static string Explain(string name, int port) =>
        $"Port {port} for {name} is already in use. Stop the other program, or choose another port with --{LocalOptions.Section}:{name}.";
}
