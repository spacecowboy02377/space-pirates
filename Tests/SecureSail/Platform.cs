using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

internal static class Platform
{
    public static async Task<int> Main()
    {
        using var fixture = new Fixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(1);
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var client = new TcpClient(AddressFamily.InterNetwork);
        await client.ConnectAsync(IPAddress.Loopback, endpoint.Port, timeout.Token);
        using var server = await listener.AcceptTcpClientAsync(timeout.Token);
        listener.Stop();
        using var from = new SslStream(client.GetStream());
        using var to = new SslStream(server.GetStream());
        var serving = to.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
            ServerCertificateContext = SslStreamCertificateContext.Create(fixture.Server, null, true),
            AllowTlsResume = false,
            AllowRenegotiation = false
        }, timeout.Token);
        var joining = from.AuthenticateAsClientAsync(new SslClientAuthenticationOptions {
            TargetHost = "localhost", CertificateChainPolicy = fixture.Policy(),
            AllowTlsResume = false, AllowRenegotiation = false
        }, timeout.Token);
        try
        {
            await await Task.WhenAny(serving, joining);
            await Task.WhenAll(serving, joining);
            if (!(from.IsAuthenticated && from.IsEncrypted && to.IsAuthenticated && to.IsEncrypted)) return 2;
            Console.WriteLine($"PASS {Environment.Version} loopback:{endpoint.Port} {from.SslProtocol} {from.NegotiatedCipherSuite} ephemeral credential");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAIL {Environment.Version} server={serving.Status} client={joining.Status}: {e.GetType().Name}: {e.Message}");
            if (e.InnerException is System.ComponentModel.Win32Exception provider)
                Console.WriteLine($"platform 0x{provider.NativeErrorCode:X8}: {provider.Message}");
            timeout.Cancel();
            client.Dispose(); server.Dispose();
            var combined = Task.WhenAll(serving, joining);
            if (await Task.WhenAny(combined, Task.Delay(2000)) != combined) return 2;
            _ = combined.Exception;
            Console.WriteLine("Both endpoints retired; listener already closed.");
            return 1;
        }
    }
}
