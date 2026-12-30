using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Solar;

// Replay before and after the patch, with no TLS test shim. Do not call the wildcard listener.
internal static class Baseline
{
    internal static int FreePort()
    {
        using var pick = new TcpListener(IPAddress.Loopback, 0);
        pick.Start(1);
        return ((IPEndPoint)pick.LocalEndpoint).Port;
    }

    internal static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
    }

    internal static int Main()
    {
        try
        {
            string code = Guid.NewGuid().ToString("N");
            int port = FreePort();
            var host = new GameSession();
            host.BeginHarbour(false);
            var guest = new GameSession();
            using (var server = new Direct(host, null, "127.0.0.1", port, code))
            using (var client = new Direct(guest, new Passage { design = 2, crew = 4, join = 0, name = "Test" }, "127.0.0.1", port, code))
            {
                var timer = Stopwatch.StartNew();
                while (guest.Self == null && timer.ElapsedMilliseconds < 4000)
                {
                    server.Poll(); client.Poll(); host.Tick(); Thread.Sleep(2);
                }
                Check(guest.Self?.rank == 2 && host.Connections == 1 && guest.Vessel.design == 2,
                    $"private TCP control 127.0.0.1:{port} captain + snapshot");
            }
            Check(host.Send == null && guest.Send == null, "release send delegates");
            var tls = typeof(Wire).Assembly.GetType("Solar.WireTls");
            Check(tls != null && typeof(Direct).GetConstructor(new[] { typeof(GameSession), typeof(Passage),
                typeof(string), typeof(int), typeof(string), tls }) != null, "Direct supports opt-in authenticated TLS");
            return 0;
        }
        catch (Exception e) { Console.WriteLine("FAIL " + e.Message); return 1; }
    }
}
