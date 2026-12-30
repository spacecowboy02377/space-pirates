using System;

namespace Solar
{
    // A clock and one PCM block, not a device. Unit tests drive this with a synthetic cursor.
    internal sealed class VoiceCapture
    {
        internal const double Duration = (double)VoicePacket.SamplesPerPacket / VoicePacket.SampleRate;
        private const int Burst = 3;
        private readonly int frames, channels, length;
        private readonly short[] mono = new short[VoicePacket.SamplesPerPacket];
        private int cursor;
        private double next;
        internal readonly float[] Input;

        private VoiceCapture(int frames, int channels, int length, double now)
        {
            this.frames = frames;
            this.channels = channels;
            this.length = length;
            next = now + Duration;
            Input = new float[frames * channels];
        }

        internal static VoiceCapture Create(int frequency, int channels, int length, double now)
        {
            int frames = (int)Math.Round(frequency * Duration);
            if (frames <= 0 || frames > 3840 || channels < 1 || channels > 8 || length < Burst * frames) return null;
            return new VoiceCapture(frames, channels, length, now);
        }

        // Never splice a partly filled packet from before a device stall into new speech.
        // Keep samples written since the last known position, subject to the usual burst cap.
        internal void DiscardStale(int lastPosition, double idle)
        {
            if (idle > Burst * Duration) cursor = lastPosition;
        }

        internal bool Take(int position, double now, out int offset)
        {
            offset = 0;
            if (position < 0 || position > length || now + 1e-7 < next) return false;
            int pending = (position - cursor + length) % length;
            if (pending < frames) return false;
            // Skip stale speech after hitches. A full ring must never become a send burst.
            if (pending > Burst * frames) cursor = (position - Burst * frames + length) % length;
            offset = cursor;
            cursor = (cursor + frames) % length;
            next = Math.Max(next, now - (Burst - 1) * Duration) + Duration;
            return true;
        }

        internal byte[] Encode()
        {
            // Average all source channels and frames in each output interval. At the
            // requested mono 16 kHz this is simply one input float per output sample.
            for (int i = 0; i < mono.Length; i++)
            {
                int first = i * frames / mono.Length;
                int last = Math.Max(first + 1, (i + 1) * frames / mono.Length);
                int start = first * channels, end = last * channels;
                float sum = 0;
                for (int j = start; j < end; j++) sum += Input[j];
                float value = Math.Clamp(sum / (end - start), -1f, 1f);
                mono[i] = (short)Math.Round(value * short.MaxValue);
            }
            return VoicePacket.Encode(mono);
        }

        internal void Clear()
        {
            Array.Clear(Input, 0, Input.Length);
            Array.Clear(mono, 0, mono.Length);
        }
    }
}
