using System;
using Solar;

// Compile-only call sites; never instantiate Unity or read a microphone here.
internal static class Api
{
    internal static IDisposable WireContract(Action<int> onPeer, Action<int, byte[]> onData)
    {
        var wire = new Wire();
        wire.Joined += onPeer;
        wire.Left += onPeer;
        wire.Message += onData;
        Action<int, string> listen = wire.Listen;
        Action<string, int, string> connect = wire.Connect;
        Action poll = wire.Poll;
        Action<int, byte[]> send = wire.Send;
        Action<int> drop = wire.Drop;
        string error = wire.Error;
        int id = wire.PeerId;
        return wire;
    }

    internal static ProximityVoice VoiceContract(ProximityVoice voice, Action<byte[]> send)
    {
        Func<byte[], bool> valid = VoicePacket.Valid;
        Func<short[], byte[]> encode = VoicePacket.Encode;
        Func<byte[], short[]> decode = VoicePacket.Decode;
        voice.Transmit = send;
        Action<int, byte[], float, float> receive = voice.Receive;
        bool talking = voice.Talking;
        string status = voice.Status;
        return voice;
    }
}
