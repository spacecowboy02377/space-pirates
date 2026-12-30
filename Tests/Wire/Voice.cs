using System;
using System.Linq;
using Solar;

internal static partial class Program
{
    private static short[] Speech()
    {
        var mono = new short[320];
        for (int i = 0; i < mono.Length; i++)
            mono[i] = (short)(13000 * Math.Sin(i * 0.17) + 4500 * Math.Sin(i * 0.31));
        return mono;
    }

    private static void VoiceCodec()
    {
        Check(VoicePacket.SampleRate == 16000 && VoicePacket.SamplesPerPacket == 320, "20 ms, 16 kHz mono");
        var mono = Speech();
        var packet = VoicePacket.Encode(mono);
        Check(VoicePacket.Valid(packet) && packet.Length == 165 && packet[0] == 250, "Invalid encoding");
        short[] decoded = VoicePacket.Decode(packet);
        Check(decoded.Length == 320 && decoded[0] == mono[0], "PCM length and predictor");
        double rms = Math.Sqrt(mono.Zip(decoded, (a, b) => Math.Pow(a - b, 2)).Average());
        Check(rms < 600, "Excess codec distortion: " + rms);
        Console.WriteLine($"  {packet.Length} bytes, synthetic PCM RMS error: {rms:F1}");
        // Independently decoded with CPython audioop.adpcm2lin, initial state (1000, 0).
        // audioop consumes high nibble first; this wire format is low nibble first.
        var vector = new byte[165];
        new byte[] { 250, 1, 0xe8, 3, 0, 0xf7, 0x48, 0x01, 0x92, 0x3b, 0x4c, 0x5d, 0x6e }.CopyTo(vector, 0);
        var expected = new short[] { 1000, 1011, 981, 977, 1011, 1024, 1028, 1046, 1036,
            1015, 1033, 1010, 1038, 997, 1058, 951, 1142 };
        Check(VoicePacket.Decode(vector).Take(expected.Length).SequenceEqual(expected), "IMA interoperability");
        var silence = new short[320];
        Check(VoicePacket.Decode(VoicePacket.Encode(silence)).SequenceEqual(silence), "Silence");
        var extremes = Enumerable.Range(0, 320).Select(i => i % 2 == 0 ? short.MinValue : short.MaxValue).ToArray();
        Check(VoicePacket.Decode(VoicePacket.Encode(extremes)).Length == 320, "PCM extrema");
        Check(VoicePacket.Decode(packet).SequenceEqual(decoded), "Packets must decode independently");
        Check(VoicePacket.Encode(null) == null && VoicePacket.Encode(new short[319]) == null &&
              VoicePacket.Encode(new short[321]) == null, "Bad PCM length");
        BadVoice(null);
        for (int i = 0; i < packet.Length; i++) BadVoice(packet.Take(i).ToArray());
        BadVoice(packet.Append((byte)0).ToArray());
        foreach (var (offset, bad) in new[] { (0, 249), (1, 2), (4, 89), (164, 255) })
        {
            var invalid = (byte[])packet.Clone();
            invalid[offset] = (byte)bad;
            BadVoice(invalid);
        }
    }

    // Feed a synthetic ring cursor, not an audio device or an emulated Unity API.
    private static void CapturePacing()
    {
        Check(VoiceCapture.Create(0, 1, 16000, 0) == null && VoiceCapture.Create(16000, 0, 16000, 0) == null &&
              VoiceCapture.Create(16000, 1, 320, 0) == null, "Invalid microphone geometry");
        var mic = VoiceCapture.Create(16000, 1, 16000, 0);
        Check(mic.Input.Length == 320, "Capture geometry");
        int count = 0;
        for (int ms = 0; ms <= 2000; ms++)
        {
            int pos = (ms * 16) % 16000;
            while (mic.Take(pos, ms / 1000d, out int offset))
            {
                Check(offset == count * 320 % 16000, "Lost samples at wrap");
                count++;
            }
        }
        Check(count == 100, "Expected 50 packets/s");
        var stalled = VoiceCapture.Create(16000, 1, 16000, 0);
        count = 0;
        while (stalled.Take(8000, 0.5, out int start))
        {
            Check(start == 7040 + count * 320, "Stale capture after a hitch");
            count++;
        }
        Check(count == 3 && !stalled.Take(8400, 0.5, out _), "No catch-up flood");
        var stereo = VoiceCapture.Create(48000, 2, 48000, 0);
        Check(stereo.Input.Length == 1920, "48 kHz stereo input");
        for (int i = 0; i < stereo.Input.Length; i++) stereo.Input[i] = (i & 1) == 0 ? 0.4f : -0.4f;
        Check(VoicePacket.Decode(stereo.Encode()).All(v => v == 0), "Stereo downmix");
        for (int i = 0; i < stereo.Input.Length; i++) stereo.Input[i] = i % 6 < 2 ? 1f : -0.5f;
        Check(VoicePacket.Decode(stereo.Encode()).All(v => v == 0), "Downsampling must average source frames");
        Array.Fill(stereo.Input, 1.5f);
        Check(VoicePacket.Decode(stereo.Encode())[0] == short.MaxValue, "PCM saturation");
        stereo.Clear();
        Check(stereo.Input.All(v => v == 0), "Stale sample storage after release");
    }

    // This wrapper is deliberately test-only. The authoritative game supplies its own.
    private static void VoiceRouting()
    {
        using var host = new Wire();
        using var talker = new Wire();
        using var near = new Wire();
        using var far = new Wire();
        Wire[] all = { host, talker, near, far };
        int port = FreePort();
        host.Listen(port, Code);
        foreach (Wire client in all.Skip(1)) client.Connect("127.0.0.1", port, Code);
        Await(() => all.Skip(1).All(w => w.PeerId > 0), all);
        var voice = VoicePacket.Encode(Speech());
        int rejected = 0, delivered = 0, finished = 0;
        var listeners = new[] { (client: near, x: -4f), (client: far, x: 21f) };
        host.Message += (sender, data) =>
        {
            Caller();
            Check(sender == talker.PeerId, "Talker identity");
            if (!VoicePacket.Valid(data)) { rejected++; return; }
            foreach (var listener in listeners)
            {
                float delta = 0 - listener.x;
                float gain = 1 - Math.Abs(delta) / 10f;
                if (gain <= 0) continue;
                var wrapper = new byte[13 + data.Length];
                wrapper[0] = 251;
                BitConverter.TryWriteBytes(wrapper.AsSpan(1), sender);
                BitConverter.TryWriteBytes(wrapper.AsSpan(5), gain);
                BitConverter.TryWriteBytes(wrapper.AsSpan(9), delta / 10f);
                data.CopyTo(wrapper, 13);
                host.Send(listener.client.PeerId, wrapper);
            }
            // TCP ordering makes this a barrier for *every* recipient, not a timed guess.
            foreach (Wire client in all.Skip(1)) host.Send(client.PeerId, new byte[] { 7 });
        };
        foreach (Wire client in all.Skip(1))
        {
            client.Message += (source, data) =>
            {
                Caller();
                Check(source == 0, "Reply origin");
                if (data.Length == 1 && data[0] == 7) { finished++; return; }
                Check(client == near && data[0] == 251, "Unrouted or out-of-range voice");
                Check(BitConverter.ToInt32(data, 1) == talker.PeerId &&
                      Math.Abs(BitConverter.ToSingle(data, 5) - 0.6f) < 0.0001f &&
                      Math.Abs(BitConverter.ToSingle(data, 9) - 0.4f) < 0.0001f, "Voice metadata");
                byte[] inner = data.Skip(13).ToArray();
                Check(inner.SequenceEqual(voice) && VoicePacket.Decode(inner).Length == 320, "Voice body");
                delivered++;
            };
        }
        talker.Send(0, new byte[] { 250 });
        talker.Send(0, new byte[] { 251, 0, 0, 0, 0 }); // Cannot supply the host wrapper.
        var bad = (byte[])voice.Clone();
        bad[4] = 100;
        talker.Send(0, bad);
        talker.Send(0, voice);
        Await(() => finished == 3, all);
        Check(rejected == 3 && delivered == 1, "Only a valid, in-range packet should be delivered");
    }

    private static void BadVoice(byte[] packet)
    {
        Check(!VoicePacket.Valid(packet) && VoicePacket.Decode(packet) == null, "Malformed voice accepted");
    }
}
