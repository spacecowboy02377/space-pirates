// Oracle observes the authoritative positions at dispatch, not a client snapshot.
// Every recipient has a separate ordered queue, including the host's local callback.
sealed class VoiceProbe(Fleet net)
{
    readonly short[] samples = new short[VoicePacket.SamplesPerPacket];
    readonly List<double> latency = new();
    int submitted, routed, expected, heard, far, crossShip, local, remote;

    internal void Send(Seat s)
    {
        samples[0] = checked((short)++submitted);
        for (int j = 1; j < samples.Length; ++j)
            samples[j] = (short)(((j * 43 + s.Id * 13 + submitted) % 89 - 44) * 53);
        var data = VoicePacket.Encode(samples);
        s.Talk++;
        if (s.Slot == 0) Expect(s, data, Stopwatch.GetTimestamp());
        s.Game.Talk(data);
    }
    internal void Expect(Seat speaker, byte[] data, long time)
    {
        routed++;
        Need(VoicePacket.Valid(data), "invalid synthetic ADPCM");
        if (speaker.Slot != 0) remote++;
        var w = net.World;
        var from = w.Player(speaker.Id);
        Need(from.hp > 0 && !from.bot && !w.Find(from.ship).Lost(), "invalid talker");
        var origin = w.Position(from);
        foreach (var s in net.Players)
        {
            if (s == speaker) continue;
            var h = w.Player(s.Id);
            Need(h.hp > 0 && !h.bot && h.room != Room.Market, "invalid listener");
            var ray = origin - w.Position(h);
            float distance = ray.Length();
            if (distance > 54) { far++; continue; }
            if (h.ship != from.ship) crossShip++;
            float gain = Math.Clamp((54 - distance) / 48, .02f, 1);
            float pan = V.Dot(ray.Unit(), w.Find(h.ship).Right()) * .72f;
            Need(s.Audio.Count < 128, "PTT listener backlog");
            s.Audio.Enqueue((from.id, data, time, gain, pan)); expected++;
        }
    }
    internal void Heard(Seat listener, int speaker, byte[] data, float gain, float pan)
    {
        Need(listener.Id != speaker && listener.Audio.Count > 0, "echo or unpredicted voice delivery");
        var block = listener.Audio.Dequeue();
        latency.Add(Ms(block.at));
        Need(speaker == block.speaker && data.AsSpan().SequenceEqual(block.packet) &&
             VoicePacket.Decode(data)?.Length == VoicePacket.SamplesPerPacket &&
             Math.Abs(gain - block.gain) <= 1f/255+.00001f && Math.Abs(pan - block.pan) <= 2f/255+.00001f,
             "wrong speaker, sequence, data or spatialization");
        listener.Heard++; heard++;
        if (listener.Slot == 0) local++;
    }
    internal object Report()
    {
        Need(routed == submitted && expected == heard && local > 0 && crossShip > 0 && far > 0 &&
            net.Slots[0].Talk > 0 && net.All.Where(s => s.Id > 0).All(s => s.Talk > 0 && s.Heard > 0), "PTT coverage or delivery");
        return new { submitted, remote, routed, expected, heard, local, crossShip, far, latencyMs = Bounds(latency) };
    }
}
