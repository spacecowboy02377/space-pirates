using System;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.Tasks;

// Launched by the fixture build only. No paths, argv, environment or log fields carry key material.
internal sealed class Relay : IDisposable
{
    private readonly Process child;
    private readonly bool require12;
    public readonly int Port;
    internal static Fixture Trusted;
    internal static bool ReverseAcceptedSocket;

    internal Relay(Fixture endpoint, int hostPort, bool require12 = false)
    {
        this.require12 = require12;
        var start = new ProcessStartInfo(@"C:\Program Files\nodejs\node.exe")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true
        };
        start.ArgumentList.Add("relay.mjs");
        start.Environment.Clear();
        start.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        start.Environment["TEMP"] = start.Environment["TMP"] = Environment.CurrentDirectory;
        child = Process.Start(start);
        try
        {
            using var privateKey = endpoint.Server.GetRSAPrivateKey();
            child.StandardInput.WriteLine(JsonSerializer.Serialize(new {
                port = hostPort, require12, key = privateKey.ExportPkcs8PrivateKeyPem(), cert = endpoint.Server.ExportCertificatePem()
            }));
            child.StandardInput.Flush();
            var line = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
            if (!int.TryParse(line, out Port) || Port < 1024 || Port > 65535) throw new Exception("TLS fixture failed to listen");
            Console.WriteLine($"fixture loopback 127.0.0.1:{Port} <-> 127.0.0.1:{hostPort}");
        }
        catch { Stop(); throw; }
    }

    private void Stop()
    {
        if (!child.HasExited) { child.Kill(); child.WaitForExit(2000); }
        child.Dispose();
    }

    public void Dispose()
    {
        try
        {
            child.StandardInput.Close();
            if (!child.WaitForExit(3000) || child.ExitCode != 0) throw new Exception("TLS fixture exit failure");
            string line = child.StandardOutput.ReadLine();
            using var status = JsonDocument.Parse(line);
            var root = status.RootElement;
            if (!root.GetProperty("closed").GetBoolean()) throw new Exception("TLS fixture listener leak");
            Console.WriteLine("fixture stopped: " + line);
            int count = root.GetProperty("pairs").GetInt32();
            var protocols = root.GetProperty("protocols");
            if (count > 0 && protocols.GetArrayLength() == 0) throw new Exception("missing negotiated TLS version");
            foreach (var item in protocols.EnumerateArray())
                if (item.GetString() != "TLSv1.2" && (require12 || item.GetString() != "TLSv1.3"))
                    throw new Exception("unexpected negotiated TLS version");
        }
        finally { Stop(); }
    }
}
