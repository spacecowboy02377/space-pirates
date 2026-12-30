# Solar direct-IP transport and push-to-talk

`../../Unity/Assets/Scripts/Network/Wire.cs` and `VoicePacket.cs` are standalone C# 9 / .NET Standard 2.1 sources. A Windows client can link just those two files. Unity additionally uses `VoiceCapture.cs` for device-independent PCM conversion and timing, and `ProximityVoice.cs` as the only Unity-dependent source. No game simulation, external packages, threads, background recording service, matchmaking, port mapping or firewall configuration are used.

## Integration

```csharp
using Solar;

var wire = new Wire();
wire.Joined += peer => { /* host: remote ID; client: server 0, wire.PeerId now assigned */ };
wire.Left += peer => { /* remove that remote endpoint */ };
wire.Message += (peer, payload) => { /* validate application data before acting */ };
// Choose one:
wire.Listen(port, code);                 // authoritative host
// wire.Connect(address, port, code);    // remote client
// Call wire.Poll() frequently, normally every Update, including during connection setup.
// Send to an admitted remote endpoint: wire.Send(peer, payload).
// On shutdown: wire.Dispose().
```

* `public sealed class Solar.Wire : IDisposable` has a public parameterless constructor, `void Listen(int port, string code)`, `void Connect(string address, int port, string code)`, `void Poll()`, `void Send(int peer, byte[] payload)`, `void Drop(int peer)`, `void Dispose()`, `event Action<int> Joined`, `event Action<int> Left`, `event Action<int, byte[]> Message`, `string Error { get; }`, `int PeerId { get; }`, `const int MaxPayload = 131072`.
* Use one owner thread for **all** calls. There is no background pump. Events run only in `Poll`; handlers may send, drop, reconnect, or dispose. Nested `Poll` is ignored. Handler exceptions propagate. A slow handler delays all peers. At least 50–60 polls/s is preferable for voice. A long pause can time out a session.
* The host is ID 0 and does not connect to itself. Host callbacks identify the authenticated connection by a positive, non-reused ID. On a client the server is remote ID 0 for **all** events, `Send` and `Drop`. The client's own `PeerId` is 0 until welcome and after disconnect. Clients cannot address one another. The transport never routes gameplay or voice automatically.
* `Send` copies the supplied bytes, including byte 0, and supports empty messages through 128 KiB inclusive. Null and oversize arguments throw `ArgumentNullException` and `ArgumentOutOfRangeException`; unavailable destinations are ignored. Do not send until `Joined`. A locally dropped link is closed immediately; `Left` for an admitted link is delivered inside the current or next `Poll`, once. A rejected handshake never creates a player.
* Another `Connect` or `Listen` on the same instance replaces the session, discards old events/queues and resets `Error`; clear old game state yourself. `Dispose` is terminal, idempotent and silent. Neither replacement, drop nor disposal drains queued application messages. For a guaranteed final action exchange an application acknowledgement before closing.
* `Error` is null on success. Check it after setup and while polling: invalid settings, bind failure, failed admission and unexpected client disconnects are reported there. A bad or slow remote client does not put the host into an error state; an admitted peer's loss appears as `Left`.

## Network and trust boundary

Use a numeric IPv4 or IPv6 address, or `localhost` (IPv4); no DNS lookup. Port range is 1–65535. `Listen` binds all interfaces, dual-stack when supported. Both players need an existing TCP route to the host. NAT or a firewall may prevent direct connections. Prefer a trusted LAN or an already configured private VPN. No service is required.

**Not encrypted.** The server uses a fresh random challenge and HMAC-SHA256 join proof, not a plaintext password. Use a unique high-entropy nonblank code of up to 128 UTF-8 bytes. This gates admission only: it does not authenticate the host, encrypt or integrity-protect traffic, stop offline guesses against weak codes, or prevent an active relay. Anyone on the path may read gameplay and speech. The host necessarily receives the speech it routes. Proximity is game policy, not a confidentiality or anti-recording guarantee. This is for private friends' matches, not an internet-facing public lobby.

TCP uses `NoDelay`, a one-byte kind and four-byte big-endian body length. The handshake is host challenge (1, 32 bytes), client proof (2, 32 bytes), host welcome (3, positive big-endian int32); then opaque data (4) and empty keepalive (5). Length and current phase are checked **before** allocating a body. Peers sending malformed control frames, negative/oversize lengths or partial frames that time out are dropped. Application payload validation remains the game's job.

Limits per host: 32 pending/admitted sockets, up to eight accepts per poll. Per link and direction: at most 128 socket I/O calls and 128 KiB plus one header per poll. Per-link outbound FIFO: 256 frames or 1 MiB including headers, whichever comes first; overflow closes only that link instead of silently deleting reliable messages. Five seconds to complete admission, two-second idle keepalives, twelve seconds without a complete incoming frame or without outbound progress while queued. TCP ordering means packet loss and large snapshots can delay voice. Avoid filling the queue with stale snapshots; send the latest state at a sustainable rate.

## Voice

`public static class Solar.VoicePacket` exposes:

```csharp
public static bool Valid(byte[] packet);
public static byte[] Encode(short[] mono);
public static short[] Decode(byte[] packet);
```

* `SampleRate = 16000`, `SamplesPerPacket = 320`: **20 ms, signed 16-bit mono PCM**, 50 blocks/s. `Encode` returns null for a null or wrong-length input. `Decode` returns null on malformed input; `Valid` is a non-allocating structural check, not authentication. Decoding is lossy and independent of other blocks.
* `PacketBytes = 165` including `Type = 250`, about 66 kbit/s before transport headers. Bytes 0–4: `250`, version `1`, little-endian signed initial sample, IMA ADPCM step index 0–88. The remaining 319 samples are low-nibble-first IMA codes, with the unused last high nibble zero. Do not prepend another 250.
* `public sealed class Solar.ProximityVoice : MonoBehaviour` has `public Action<byte[]> Transmit`, `public void Receive(int talker, byte[] packet, float gain, float pan)`, `public bool Talking { get; }`, `public string Status { get; }`. Add one to the local player, with an AudioListener and **Active Input Handling = Input Manager or Both**. Assign `voice.Transmit = packet => wire.Send(0, packet);` only while connected; clear on disconnect. For a local host, call the same authority-side routing function with talker 0 instead of sending to itself.
* Start requires a new V press in a focused game with a transmitter. Release, focus loss, pause, disable or removing the transmitter stops capture. Failure is reported via `Status`; automatic retries while holding V are avoided. No microphone is activated by `Receive`. Uplink is paced to 50 packets/s with a three-packet catch-up bound. Playback uses a bounded pool of 48 reusable clips/sources, nominal 40 ms initial scheduling lead and a per-talker backlog limit. Saturated playback drops excess audio. No Unity API is called from a worker thread.
* **Host policy:** require `VoicePacket.Valid`, rate-limit each sender independently (e.g. 50/s with a small burst allowance), derive the speaker from the connection rather than any client field, and check distance, eligibility and gain against authoritative game state. Never rebroadcast to everyone. Only forward a server-authored wrapper containing the speaker, gain, pan and unchanged packet to eligible listeners. Decode that wrapper on the receiving client and call `voice.Receive(talker, packet, gain, pan)` with the inner packet including 250. Expected gain 0–1 and pan −1…1. `Voice.cs` contains a test-only example, not a required game protocol.

## Standalone verification (Windows)

From `D:\space pirates\Tests\Wire`:

```powershell
dotnet run --project Wire.Tests.csproj -c Release
dotnet build UnityCheck/UnityCheck.csproj -c Release
```

The console harness uses local TCP with ephemeral ports, including malformed raw peers and a simulated authoritative relay. Run on a trusted network: the real `Listen` path binds all interfaces during tests. No Unity process, live microphone or audio output is used. The timeout test intentionally lasts about twelve seconds. To select cases append `-- VoiceCodec` or `-- TwoClients Snapshot VoiceRouting BadFrames`. The harness exits nonzero on failure or an entirely unknown selection. The offline SDK 8 build uses the adjacent `global.json`; SDK 10 from the game root also works. `UnityCheck` compiles against installed Unity assemblies only; override `-p:UnityManaged=".../Editor/Data/Managed/UnityEngine"` as needed. It never starts the editor.

**Checks performed:** C# 9 / .NET Standard 2.1 library and harness builds passed under SDKs 8 and 10. Unity compile checks passed with 0 warnings / 0 errors against 2022.3.57f1 editor and 2022.3.44f1 Windows x64 Mono player assemblies. Four device- and socket-free cases passed on both .NET 8 and 10 (`-- FrameBoundaries SendQueue VoiceCodec CapturePacing`):

* `FrameBoundaries`: incremental encode/decode including 131,072 bytes, empty messages, fragmented headers, malformed lengths and rejection of pre-admission data.
* `SendQueue`: byte/count backpressure, partial writes, buffer ownership, FIFO and recovery of capacity.
* `VoiceCodec`: independently decoded IMA vector, synthetic PCM (165 bytes, RMS error 166.3 signed PCM units), silence, extrema, invalid sizes, index, padding, version and tag.
* `CapturePacing`: 100 blocks over two synthetic seconds, ring wrap, a three-block burst after a hitch, stereo downmix, 48 kHz conversion, clipping and sample clearing.

Socket cases are compiled but unrun: the run approval expired. Physical device permissions, playback timing, WAN connectivity and Unity runtime behavior are not covered by these checks.
