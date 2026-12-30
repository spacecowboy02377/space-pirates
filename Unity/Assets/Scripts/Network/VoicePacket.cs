using System;
using System.Buffers.Binary;

namespace Solar
{
    /// <summary>Independent IMA ADPCM blocks: 20 ms of 16 kHz signed mono PCM per packet.</summary>
    public static class VoicePacket
    {
        public const byte Type = 250;
        public const int SampleRate = 16000, SamplesPerPacket = 320, PacketBytes = 165;
        private const byte Version = 1;
        private const int Header = 5;

        private static readonly int[] Step =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31,
            34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143,
            157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544,
            598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878,
            2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
            5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899,
            15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };
        private static readonly int[] IndexDelta = { -1, -1, -1, -1, 2, 4, 6, 8 };

        // The first sample is literal, leaving one unused high nibble in the last byte.
        public static bool Valid(byte[] packet) => packet != null && packet.Length == PacketBytes &&
            packet[0] == Type && packet[1] == Version && packet[4] < Step.Length &&
            (packet[PacketBytes - 1] & 0xf0) == 0;

        /// <summary>Returns null unless mono contains exactly 320 samples.</summary>
        public static byte[] Encode(short[] mono)
        {
            if (mono == null || mono.Length != SamplesPerPacket) return null;
            var packet = new byte[PacketBytes];
            packet[0] = Type;
            packet[1] = Version;
            BinaryPrimitives.WriteInt16LittleEndian(packet.AsSpan(2), mono[0]);
            int predictor = mono[0], index = 0;
            int initialDelta = Math.Abs(mono[1] - predictor);
            while (index < Step.Length - 1 && Step[index] < initialDelta) index++;
            packet[4] = (byte)index;
            for (int n = 0; n < SamplesPerPacket - 1; n++)
            {
                int delta = mono[n + 1] - predictor, step = Step[index];
                int code = delta < 0 ? 8 : 0;
                delta = Math.Abs(delta);
                if (delta >= step) { code |= 4; delta -= step; }
                if (delta >= (step >> 1)) { code |= 2; delta -= step >> 1; }
                if (delta >= (step >> 2)) code |= 1;
                packet[Header + n / 2] |= (byte)(code << (4 * (n & 1)));
                Advance(code, ref predictor, ref index);
            }
            return packet;
        }

        /// <summary>Returns null for a malformed block. No state is shared between packets.</summary>
        public static short[] Decode(byte[] packet)
        {
            if (!Valid(packet)) return null;
            var mono = new short[SamplesPerPacket];
            int predictor = BinaryPrimitives.ReadInt16LittleEndian(packet.AsSpan(2)), index = packet[4];
            mono[0] = (short)predictor;
            for (int n = 0; n < SamplesPerPacket - 1; n++)
            {
                int code = (packet[Header + n / 2] >> (4 * (n & 1))) & 15;
                Advance(code, ref predictor, ref index);
                mono[n + 1] = (short)predictor;
            }
            return mono;
        }

        private static void Advance(int code, ref int predictor, ref int index)
        {
            int step = Step[index], delta = step >> 3;
            if ((code & 4) != 0) delta += step;
            if ((code & 2) != 0) delta += step >> 1;
            if ((code & 1) != 0) delta += step >> 2;
            predictor = Math.Clamp(predictor + ((code & 8) == 0 ? delta : -delta), short.MinValue, short.MaxValue);
            index = Math.Clamp(index + IndexDelta[code & 7], 0, Step.Length - 1);
        }
    }
}
