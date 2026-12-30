using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using Solar;

// No listener, host startup, Direct, real socket, wall clock or caller-supplied save path.
// Replay one UI message at a time and expose the actual Frame plus exact slot contents.
Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
int[] designs = { 2, 5, 10, 24 };
string dir = Path.Combine(AppContext.BaseDirectory, "bank-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
using var capture = new FrameSink();
var bridge = new Bridge(capture, dir);
const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
var dispatch = typeof(Bridge).GetMethod("Dispatch", instance).CreateDelegate<Action<byte[]>>(bridge);
var frame = typeof(Bridge).GetMethod("Frame", instance).CreateDelegate<Func<CancellationToken,Task>>(bridge);
SoloSlot held = null;
string Primary(int design) => Path.Combine(dir, $"Captain-{design:00}.json");
string ReadBank(int design, string suffix) {
    string file = Primary(design) + suffix;
    return File.Exists(file) ? File.ReadAllText(file) : null;
}
try {
    while (Console.ReadLine() is string line) {
        if (line == "seed") {
            foreach (int design in designs) {
                using var slot = new SoloSlot(dir, design);
                if (slot.Load(false, out _) != null || !slot.Commit(new Ledger {
                    design=design, credits=8300+design, contract=2, kit=3, blade=1, gun=2,
                    plates=2, rig=1, level=3, crawl=true
                })) throw new InvalidOperationException("Expected an empty private slot");
            }
        } else if (line == "hold05") {
            held = new SoloSlot(dir, 5); // Real second writer, same throwaway save root.
        } else if (line == "release05") {
            held.Dispose(); held = null;
        } else if (line == "hide10") {
            // The real loader must recover its own backup before any normal-load receipt.
            File.Move(Primary(10), Primary(10) + ".aside");
        } else dispatch(Encoding.UTF8.GetBytes(line));
        await frame(CancellationToken.None);
        Console.WriteLine("{\"bank\":" + Codec.Print(designs.ToDictionary(d=>d, d=>ReadBank(d,""))) +
                          ",\"backup\":" + Codec.Print(designs.ToDictionary(d=>d, d=>ReadBank(d,".bak"))) +
                          ",\"packet\":" + capture.Packet + "}");
    }
} finally {
    held?.Dispose();
    dispatch(Encoding.UTF8.GetBytes("{\"op\":\"stop\"}"));
    Directory.Delete(dir, true);
}

sealed class FrameSink : WebSocket {
    public string Packet { get; private set; }
    public override Task SendAsync(ArraySegment<byte> data, WebSocketMessageType type, bool end, CancellationToken ct) {
        if (!end || type != WebSocketMessageType.Text) throw new InvalidDataException("Expected one UI frame");
        Packet = Encoding.UTF8.GetString(data);
        return Task.CompletedTask;
    }
    public override WebSocketState State => WebSocketState.Open;
    public override WebSocketCloseStatus? CloseStatus => null;
    public override string CloseStatusDescription => null;
    public override string SubProtocol => null;
    public override void Dispose() { }
    public override void Abort() => throw new NotSupportedException();
    public override Task CloseAsync(WebSocketCloseStatus code,string text,CancellationToken ct) => throw new NotSupportedException();
    public override Task CloseOutputAsync(WebSocketCloseStatus code,string text,CancellationToken ct) => throw new NotSupportedException();
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> data,CancellationToken ct) => throw new NotSupportedException();
}
