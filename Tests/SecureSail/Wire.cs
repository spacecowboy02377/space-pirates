using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Solar
{
    /// <summary>
    /// Single-owner TCP transport. Only Poll dispatches events. The default remains
    /// private TCP; opt-in TLS must finish before any game framing is exchanged.
    /// </summary>
    public sealed class Wire : IDisposable
    {
        public const int MaxPayload = 128 * 1024;
        private const int MaxLinks = 32, HeaderSize = 5, MaxQueuedBytes = 1024 * 1024;
        private const double JoinTimeout = 5, IdleTimeout = 12, Heartbeat = 2;

        internal enum Kind : byte { Challenge = 1, Proof, Welcome, Data, KeepAlive }
        internal enum Phase { Connecting, AwaitChallenge, AwaitProof, AwaitWelcome, Ready, Closed }

        // Receive directly into the unfilled segment. A partial read never creates a
        // message; an empty data frame is represented by a non-null zero-length array.
        internal sealed class FrameReader
        {
            private readonly byte[] header = new byte[HeaderSize];
            private byte[] body;
            private int filled;

            internal ArraySegment<byte> Pending
            {
                get
                {
                    byte[] buffer = body ?? header;
                    return new ArraySegment<byte>(buffer, filled, buffer.Length - filled);
                }
            }

            internal bool Commit(int bytes, Phase phase, out Kind kind, out byte[] payload)
            {
                payload = null;
                kind = (Kind)header[0];
                filled += bytes;
                if (filled != (body ?? header).Length) return true;
                filled = 0;
                if (body == null)
                {
                    int size = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1));
                    if (!Allowed(phase, kind, size)) return false;
                    body = size == 0 ? Array.Empty<byte>() : new byte[size];
                    if (size > 0) return true;
                }
                payload = body;
                body = null;
                return true;
            }
        }

        // Count the entire head frame until it drains: partial writes still retain its full array.
        internal sealed class Outbox
        {
            private readonly Queue<byte[]> frames = new Queue<byte[]>();
            private int bytes, sent;
            internal int Count => frames.Count;

            internal ArraySegment<byte> Pending
            {
                get
                {
                    byte[] frame = frames.Peek();
                    return new ArraySegment<byte>(frame, sent, frame.Length - sent);
                }
            }

            internal bool TryEnqueue(Kind kind, byte[] body)
            {
                int size = HeaderSize + body.Length;
                if (bytes + size > MaxQueuedBytes || frames.Count >= 256) return false;
                frames.Enqueue(EncodeFrame(kind, body));
                bytes += size;
                return true;
            }

            internal void Advance(int written)
            {
                sent += written;
                if (sent != frames.Peek().Length) return;
                bytes -= frames.Dequeue().Length;
                sent = 0;
            }
        }

        private sealed class Link
        {
            internal readonly Socket Socket;
            internal TlsPipe Secure;
            internal readonly Outbox Output = new Outbox();
            internal readonly FrameReader Input = new FrameReader();
            internal byte[] ExpectedProof;
            internal int Id;
            internal bool Joined;
            internal Phase State;
            internal double LastRead, LastWrite;

            internal Link(Socket socket, Phase state)
            {
                Socket = socket;
                State = state;
                LastRead = LastWrite = Now;
            }

            internal void Close()
            {
                if (State == Phase.Closed) return;
                State = Phase.Closed;
                Socket.Dispose();
                Secure?.Dispose();
                ExpectedProof = null;
            }
        }

        private readonly WireTls tls;
        private bool RequiresTls => tls != null;
        public Wire() { }
        public Wire(WireTls tls) => this.tls = tls ?? throw new ArgumentNullException(nameof(tls));

        private List<Link> links = new List<Link>();
        private Socket listener;
        private byte[] key;
        private int nextId;
        private bool polling, disposed;
        private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

        public event Action<int> Joined;
        public event Action<int> Left;
        public event Action<int, byte[]> Message;
        public string Error { get; private set; }
        public int PeerId { get; private set; }

        public void Listen(int port, string code) => Listen(port, code, Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any);

        internal void Listen(int port, string code, IPAddress address)
        {
            if (!Begin(port, code)) return;
            if (RequiresTls && (!tls.IsServer || !IPAddress.IsLoopback(address)))
            {
                Reset("TLS prototype needs a server certificate and explicit loopback bind.");
                return;
            }
            try
            {
                listener = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                if (address == IPAddress.IPv6Any) listener.DualMode = true;
                listener.Blocking = false;
                listener.Bind(new IPEndPoint(address, port));
                listener.Listen(MaxLinks);
            }
            catch (SocketException e) { Reset("Cannot listen: " + e.Message); }
        }

        public void Connect(string address, int port, string code)
        {
            if (!Begin(port, code)) return;
            if (string.Equals(address, "localhost", StringComparison.OrdinalIgnoreCase)) address = "127.0.0.1";
            if (!IPAddress.TryParse(address, out var ip))
            {
                Reset("Enter a numeric IP address or localhost.");
                return;
            }
            if (RequiresTls && (tls.IsServer || !IPAddress.IsLoopback(ip)))
            {
                Reset("TLS prototype needs a client identity target and loopback address.");
                return;
            }
            try
            {
                var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                var link = new Link(socket, Phase.Connecting);
                links.Add(link);
                Configure(socket);
                socket.Connect(new IPEndPoint(ip, port));
                link.State = Phase.AwaitChallenge;
            }
            catch (SocketException e) when (Pending(e.SocketErrorCode)) { /* Complete in Poll. */ }
            catch (SocketException e) { Reset("Cannot connect: " + e.Message); }
        }

        private bool Begin(int port, string code)
        {
            if (disposed) throw new ObjectDisposedException(nameof(Wire));
            Reset(null);
            if (port < 1 || port > 65535) Error = "Port must be 1–65535.";
            else if (string.IsNullOrWhiteSpace(code) || code.Length > 128 || Encoding.UTF8.GetByteCount(code) > 128)
                Error = "Use a nonblank join code of at most 128 UTF-8 bytes.";
            else key = Encoding.UTF8.GetBytes(code);
            return Error == null;
        }

        private static void Configure(Socket socket)
        {
            socket.NoDelay = true;
            socket.Blocking = false;
            socket.SendBufferSize = 64 * 1024;
            socket.ReceiveBufferSize = 128 * 1024;
        }

        private static bool Pending(SocketError error) => error == SocketError.WouldBlock ||
            error == SocketError.InProgress || error == SocketError.AlreadyInProgress;

        private byte[] Proof(byte[] challenge)
        {
            using var mac = new HMACSHA256(key);
            return mac.ComputeHash(challenge);
        }

        private void Accept()
        {
            for (int i = 0; i < 8; i++)
            {
                Socket socket = null;
                try
                {
                    if (!listener.Poll(0, SelectMode.SelectRead)) break;
                    socket = listener.Accept();
                    if (links.Count >= MaxLinks) { socket.Dispose(); continue; }
                    Configure(socket);
                    links.Add(new Link(socket, Phase.AwaitProof));
                }
                catch (SocketException e)
                {
                    socket?.Dispose();
                    if (socket == null && !Pending(e.SocketErrorCode) && e.SocketErrorCode != SocketError.ConnectionReset &&
                        e.SocketErrorCode != SocketError.ConnectionAborted) Error = "Cannot accept: " + e.Message;
                    break;
                }
            }
        }

        public void Poll()
        {
            if (polling || disposed) return;
            polling = true;
            try
            {
                if (listener != null) Accept();
                var session = links;
                for (int i = session.Count - 1; i >= 0; i--)
                {
                    Link link = session[i];
                    Pump(link);
                    if (session != links) return; // A callback started a different session.
                    if (link.State != Phase.Closed) continue;
                    session.RemoveAt(i);
                    if (link.Joined) Left?.Invoke(link.Id);
                    if (session != links) return;
                }
            }
            finally { polling = false; }
        }

        private void Pump(Link link)
        {
            if (link.State == Phase.Closed) return;
            double now = Now;
            if (now - link.LastRead >= (link.Joined ? IdleTimeout : JoinTimeout) ||
                (link.Output.Count != 0 && now - link.LastWrite >= IdleTimeout))
            {
                Close(link, "Connection timed out.");
                return;
            }
            if (link.State == Phase.Connecting && !FinishConnect(link)) return;
            if (RequiresTls)
            {
                link.Secure ??= new TlsPipe(link.Socket, tls, JoinTimeout - (now - link.LastRead));
                if (!link.Secure.Ready)
                {
                    if (link.Secure.Failed) Close(link, "TLS authentication failed.");
                    return;
                }
            }
            if (link.State == Phase.AwaitProof && link.ExpectedProof == null)
            {
                var challenge = new byte[32];
                RandomNumberGenerator.Fill(challenge);
                link.ExpectedProof = Proof(challenge);
                Queue(link, Kind.Challenge, challenge);
            }
            Read(link);
            if (link.State == Phase.Closed) return;
            if (link.Joined && link.Output.Count == 0 && now - link.LastWrite >= Heartbeat)
                Queue(link, Kind.KeepAlive, Array.Empty<byte>());
            Flush(link);
        }

        private bool FinishConnect(Link link)
        {
            try
            {
                var socket = link.Socket;
                if (!socket.Poll(0, SelectMode.SelectWrite) && !socket.Poll(0, SelectMode.SelectError)) return false;
                var error = (SocketError)(int)socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error);
                if (error != SocketError.Success) { Close(link, "Cannot connect: " + error); return false; }
                link.State = Phase.AwaitChallenge;
                return true;
            }
            catch (SocketException e) { Close(link, "Cannot connect: " + e.Message); return false; }
        }

        // Length is checked against the current phase *before* allocating a body. Partial
        // headers/bodies survive the frame; limits bound both tiny messages and large bursts.
        private void Read(Link link)
        {
            int budget = MaxPayload + HeaderSize;
            for (int i = 0; i < 128 && budget > 0 && link.State != Phase.Closed; i++)
            {
                var input = link.Input.Pending;
                int count = Math.Min(budget, input.Count);
                int n = RequiresTls ? link.Secure.Read(input, count, out SocketError error) :
                    link.Socket.Receive(input.Array, input.Offset, count, SocketFlags.None, out error);
                if (Pending(error)) return;
                if (error != SocketError.Success || n == 0)
                {
                    Close(link, link.Joined ? "Connection closed." : "Join failed. Check the code and host availability.");
                    return;
                }
                budget -= n;
                if (!link.Input.Commit(n, link.State, out Kind kind, out byte[] body))
                {
                    Close(link, "Invalid frame.");
                    return;
                }
                if (body != null) Dispatch(link, kind, body);
            }
        }

        private static bool Allowed(Phase phase, Kind kind, int size) => phase switch
        {
            Phase.AwaitChallenge => kind == Kind.Challenge && size == 32,
            Phase.AwaitProof => kind == Kind.Proof && size == 32,
            Phase.AwaitWelcome => kind == Kind.Welcome && size == 4,
            Phase.Ready => (kind == Kind.Data && size >= 0 && size <= MaxPayload) ||
                           (kind == Kind.KeepAlive && size == 0),
            _ => false
        };

        private void Dispatch(Link link, Kind kind, byte[] body)
        {
            switch (kind)
            {
                case Kind.Challenge:
                    Queue(link, Kind.Proof, Proof(body));
                    link.State = Phase.AwaitWelcome;
                    return;
                case Kind.Proof:
                    if (!CryptographicOperations.FixedTimeEquals(body, link.ExpectedProof) || nextId == int.MaxValue)
                    {
                        Close(link, "Join rejected.");
                        return;
                    }
                    link.ExpectedProof = null;
                    link.Id = ++nextId;
                    byte[] welcome = new byte[4];
                    BinaryPrimitives.WriteInt32BigEndian(welcome, link.Id);
                    Queue(link, Kind.Welcome, welcome);
                    break;
                case Kind.Welcome:
                    int id = BinaryPrimitives.ReadInt32BigEndian(body);
                    if (id <= 0) { Close(link, "Invalid peer ID."); return; }
                    PeerId = id;
                    break;
                case Kind.Data:
                case Kind.KeepAlive:
                    link.LastRead = Now;
                    if (kind == Kind.Data) Message?.Invoke(link.Id, body);
                    return;
            }
            link.LastRead = Now;
            link.State = Phase.Ready;
            link.Joined = true;
            Joined?.Invoke(link.Id);
        }

        public void Send(int peer, byte[] payload)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            if (payload.Length > MaxPayload) throw new ArgumentOutOfRangeException(nameof(payload));
            foreach (var link in links)
                if (link.Id == peer && link.State == Phase.Ready) { Queue(link, Kind.Data, payload); return; }
        }

        private void Queue(Link link, Kind kind, byte[] body)
        {
            if (link.Output.Count == 0) link.LastWrite = Now;
            // Reliable messages cannot be silently omitted without desynchronizing state.
            if (!link.Output.TryEnqueue(kind, body)) Close(link, "Outgoing queue full.");
        }

        internal static byte[] EncodeFrame(Kind kind, byte[] body)
        {
            var frame = new byte[HeaderSize + body.Length];
            frame[0] = (byte)kind;
            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), body.Length);
            Buffer.BlockCopy(body, 0, frame, HeaderSize, body.Length);
            return frame;
        }

        private void Flush(Link link)
        {
            int budget = MaxPayload + HeaderSize;
            for (int i = 0; i < 128 && link.Output.Count > 0 && budget > 0; i++)
            {
                var output = link.Output.Pending;
                int count = Math.Min(budget, output.Count);
                int n = RequiresTls ? link.Secure.Write(output, count, out SocketError error) :
                    link.Socket.Send(output.Array, output.Offset, count, SocketFlags.None, out error);
                if (Pending(error)) return;
                if (error != SocketError.Success || n == 0) { Close(link, "Send failed: " + error); return; }
                link.LastWrite = Now;
                link.Output.Advance(n);
                budget -= n;
            }
        }

        public void Drop(int peer)
        {
            foreach (var link in links)
                if (link.Id == peer && (listener == null || link.Joined)) { Close(link, null); return; }
        }

        private void Close(Link link, string reason)
        {
            if (link.State == Phase.Closed) return;
            link.Close();
            if (listener != null) return; // A peer failure is not a listener failure.
            Error = reason;
            PeerId = 0;
        }

        private void Reset(string error)
        {
            listener?.Dispose();
            listener = null;
            foreach (var link in links) link.Close();
            links = new List<Link>();
            PeerId = 0;
            Error = error;
            if (key != null) Array.Clear(key, 0, key.Length);
            key = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Reset(null);
            Joined = Left = null;
            Message = null;
        }
    }

    /// <summary>Borrow the host certificate for the whole match. Never use the route as an implicit TLS identity.</summary>
    public sealed class WireTls
    {
        private readonly X509Certificate2 certificate;
        private readonly string target;
        internal bool IsServer => certificate != null;
#if NET8_0_OR_GREATER
        private const SslProtocols Versions = SslProtocols.Tls12 | SslProtocols.Tls13;
#else
        private const SslProtocols Versions = SslProtocols.Tls12;
#endif
        private WireTls(X509Certificate2 certificate, string target)
        {
            this.certificate = certificate;
            this.target = target;
        }

        public static WireTls Server(X509Certificate2 certificate)
        {
            if (certificate == null || !certificate.HasPrivateKey)
                throw new ArgumentException("TLS hosting requires a certificate with its private key.");
            return new WireTls(certificate, null);
        }

        public static WireTls Client(string expectedHost)
        {
            if (string.IsNullOrWhiteSpace(expectedHost) || expectedHost.Length > 253 ||
                expectedHost.IndexOf('\0') >= 0 || Uri.CheckHostName(expectedHost) == UriHostNameType.Unknown)
                throw new ArgumentException("Supply the expected TLS certificate name or IP.");
            return new WireTls(null, expectedHost);
        }

        internal Task Authenticate(SslStream stream, CancellationToken stop)
        {
            if (IsServer)
                return stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificate = certificate, EnabledSslProtocols = Versions,
                    AllowRenegotiation = false, ClientCertificateRequired = false,
#if NET8_0_OR_GREATER
                    AllowTlsResume = false,
#endif
                }, stop);
            return stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = target, EnabledSslProtocols = Versions, AllowRenegotiation = false,
                CertificateRevocationCheckMode = X509RevocationMode.Online,
#if NET8_0_OR_GREATER
                AllowTlsResume = false,
#endif
            }, stop);
        }
    }

    // No game state, callbacks, queue or second reader/writer on the worker side.
    // FrameReader and Outbox retain ownership of a pending slice until Poll commits it.
    internal sealed class TlsPipe : IDisposable
    {
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Task handshake;
        private SslStream stream;
        private Task<int> read, write;
        internal bool Ready => handshake.Status == TaskStatus.RanToCompletion;
        internal bool Failed => handshake.IsFaulted || handshake.IsCanceled;

        internal TlsPipe(Socket socket, WireTls settings, double seconds)
        {
            // Certificate processing can run synchronously even on async entry points.
            handshake = Task.Run(async () =>
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
                socket.Blocking = true; // NetworkStream requirement; only async I/O after this.
                stream = new SslStream(new NetworkStream(socket, ownsSocket: false));
                await settings.Authenticate(stream, deadline.Token).ConfigureAwait(false);
                deadline.Token.ThrowIfCancellationRequested();
                if (!stream.IsAuthenticated || !stream.IsEncrypted || !stream.IsSigned)
                    throw new AuthenticationException("Required TLS protections unavailable.");
            }, stop.Token);
        }

        internal int Read(ArraySegment<byte> data, int count, out SocketError error)
        {
            read ??= Transfer(data, count, false);
            return Consume(ref read, out error);
        }

        internal int Write(ArraySegment<byte> data, int count, out SocketError error)
        {
            write ??= Transfer(data, count, true);
            return Consume(ref write, out error);
        }

        private async Task<int> Transfer(ArraySegment<byte> data, int count, bool sending)
        {
            if (!sending) return await stream.ReadAsync(data.Array, data.Offset, count, stop.Token).ConfigureAwait(false);
            await stream.WriteAsync(data.Array, data.Offset, count, stop.Token).ConfigureAwait(false);
            return count;
        }

        private static int Consume(ref Task<int> op, out SocketError error)
        {
            if (!op.IsCompleted) { error = SocketError.WouldBlock; return 0; }
            if (op.Status != TaskStatus.RanToCompletion) { error = SocketError.ConnectionAborted; return 0; }
            int n = op.Result; // Already complete. On failure Dispose observes the fault instead.
            op = null;
            error = SocketError.Success;
            return n;
        }

        public void Dispose()
        {
            // Link has closed the socket. Retire detached work without waiting on the Poll thread.
            stop.Cancel();
            Task.WhenAll(handshake, read ?? Task.CompletedTask, write ?? Task.CompletedTask).ContinueWith(done =>
            {
                _ = done.Exception;
                stream?.Dispose();
                stop.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }
}
