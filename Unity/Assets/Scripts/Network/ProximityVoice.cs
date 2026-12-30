using System;
using UnityEngine;

namespace Solar
{
    /// <summary>Attach once to the local client. Transmit and Receive both run on Unity's main thread.</summary>
    [DisallowMultipleComponent]
    public sealed class ProximityVoice : MonoBehaviour
    {
        public Action<byte[]> Transmit;
        public bool Talking { get; private set; }
        public string Status { get; private set; } = Ready;

        private const string Ready = "Hold V to talk";
        private AudioClip capture;
        private VoiceCapture blocks;
        private string device;
        private int lastPosition;
        private double lastProgress;
        private bool paused;
        // Flight's sound switch sets the listener volume to zero. Mute is two-way.
        private bool Muted => paused || AudioListener.pause || AudioListener.volume <= 0;

        // Each source owns one short, reusable clip. Scheduling on the DSP clock keeps
        // adjacent blocks contiguous even when multiple packets arrive during one Update.
        private sealed class Slot
        {
            internal AudioSource Source;
            internal int Talker;
            internal double End;
        }

        private readonly Slot[] slots = new Slot[48];
        private readonly float[] output = new float[VoicePacket.SamplesPerPacket];

        private void Update()
        {
            if (Muted) { Silence(); return; }
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Application.isFocused || !Input.GetKey(KeyCode.V) || Transmit == null)
            {
                if (capture != null) StopCapture(Ready);
                return;
            }
            // A release and a new press can both land between Updates. Never drain
            // the previous recording across that gap, even if V is held again.
            if (Input.GetKeyDown(KeyCode.V))
            {
                if (capture != null) StopCapture(Ready);
                StartCapture();
            }
            if (capture != null) PumpCapture();
#else
            Status = "Voice needs Input Manager or Both in Active Input Handling";
#endif
        }

        private void StartCapture()
        {
            try
            {
                string[] names = Microphone.devices;
                if (names.Length == 0 || Microphone.IsRecording(names[0]))
                {
                    Status = "No available microphone";
                    return;
                }
                // Pin the device for End even if the system default changes while V is down.
                device = names[0];
                capture = Microphone.Start(device, true, 1, VoicePacket.SampleRate);
                if (capture == null) { Status = "Microphone unavailable; check permissions"; return; }
                lastProgress = Time.realtimeSinceStartupAsDouble;
                blocks = VoiceCapture.Create(capture.frequency, capture.channels, capture.samples, lastProgress);
                if (blocks == null)
                {
                    StopCapture("Unsupported microphone format");
                    return;
                }
                lastPosition = 0;
                Status = "Starting microphone";
            }
            catch (Exception e) when (e is UnityException || e is ArgumentException)
            {
                StopCapture("Microphone unavailable; check permissions");
            }
        }

        private void PumpCapture()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            int position;
            try { position = Microphone.GetPosition(device); }
            catch (Exception e) when (e is UnityException || e is ArgumentException)
            {
                StopCapture("Microphone unavailable");
                return;
            }
            if (position < 0 || (position == lastPosition && now - lastProgress > 2))
            {
                StopCapture("Microphone stalled; check permissions");
                return;
            }
            blocks.DiscardStale(lastPosition, now - lastProgress);
            if (position != lastPosition) { lastProgress = now; lastPosition = position; }
            while (capture != null && Transmit != null && blocks.Take(position, now, out int offset))
            {
                if (!capture.GetData(blocks.Input, offset)) { StopCapture("Cannot read microphone"); return; }
                Talking = true;
                Status = "Talking";
                Transmit(blocks.Encode());
            }
        }

        private void StopCapture(string status)
        {
            Talking = false;
            Status = status;
            if (capture == null) return;
            try { Microphone.End(device); }
            catch (Exception e) when (e is UnityException || e is ArgumentException) { Status = "Microphone disconnected"; }
            Destroy(capture);
            capture = null;
            device = null;
            blocks?.Clear();
            blocks = null;
        }

        public void Receive(int talker, byte[] packet, float gain, float pan)
        {
            if (!isActiveAndEnabled) return;
            // A network poll can observe a brief mute before our next Update.
            if (Muted) { Silence(); return; }
            if (talker < 0 || !VoicePacket.Valid(packet) || !float.IsFinite(gain) || !float.IsFinite(pan) ||
                gain <= 0) return;
            double now = AudioSettings.dspTime, start = 0;
            int available = -1;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot != null && slot.Talker == talker) start = Math.Max(start, slot.End);
                if (available < 0 && (slot == null || (slot.End <= now && !slot.Source.isPlaying))) available = i;
            }
            if (available < 0 || start > now + 0.1) return;
            if (start < now + 0.005) start = now + 0.04;
            Slot selected = slots[available] ??= CreateSlot();
            short[] samples = VoicePacket.Decode(packet);
            for (int i = 0; i < output.Length; i++) output[i] = samples[i] / 32768f;
            var source = selected.Source;
            if (!source.clip.SetData(output, 0)) return;
            source.volume = Mathf.Clamp01(gain);
            source.panStereo = Mathf.Clamp(pan, -1f, 1f);
            source.PlayScheduled(start);
            selected.End = start + VoiceCapture.Duration;
            selected.Talker = talker;
        }

        private Slot CreateSlot()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = false;
            source.clip = AudioClip.Create("Proximity voice", VoicePacket.SamplesPerPacket, 1, VoicePacket.SampleRate, false);
            return new Slot { Source = source };
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopCapture(Ready);
        }

        private void OnApplicationPause(bool value)
        {
            paused = value;
            if (paused) Silence();
        }

        private void Silence()
        {
            StopCapture(Ready);
            // Listener pause freezes DSP time. Cancel both playing and future blocks
            // instead of letting a quick unmute/resume play the old conversation.
            foreach (Slot slot in slots)
            {
                if (slot == null || slot.End == 0) continue;
                slot.Source.Stop();
                slot.End = 0;
            }
        }

        private void OnDisable()
        {
            StopCapture(Ready);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                AudioSource source = slots[i].Source;
                if (source != null)
                {
                    source.Stop();
                    Destroy(source.clip);
                    Destroy(source);
                }
                slots[i] = null;
            }
        }
    }
}
