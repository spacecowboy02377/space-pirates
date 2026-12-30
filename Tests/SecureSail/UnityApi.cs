using System.Security.Cryptography.X509Certificates;
using Solar;

// Compilation only: both opt-in overloads resolve alongside the existing APIs.
internal static class SecureSailApi
{
    internal static Direct Play(GameSession session, Passage start, int port, string invite,
        X509Certificate2 hostCertificate, string expectedHost)
    {
        WireTls mode = session.Hosting ? WireTls.Server(hostCertificate) : WireTls.Client(expectedHost);
        return new Direct(session, start, "127.0.0.1", port, invite, mode);
    }
}
