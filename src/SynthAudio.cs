using System;
using System.IO;
using System.Media;

namespace NeonPulse
{
    public static class SynthAudio
    {
        private const int SampleRate = 22050;
        private static bool initialized = false;
        private static bool muted = false;
        private static DateTime lastPlayUtc = DateTime.MinValue;

        private static byte[] wavSwitch;
        private static byte[] wavOrb;
        private static byte[] wavNearMiss;
        private static byte[] wavDash;
        private static byte[] wavShield;
        private static byte[] wavCrash;

        public static bool Muted
        {
            get { return muted; }
            set { muted = value; }
        }

        public static void Initialize()
        {
            if (initialized) return;
            wavSwitch = BuildSweepWav(420, 620, 0.045, 0.16, false);
            wavOrb = BuildChordWav(new double[] { 660, 880, 1320 }, 0.11, 0.22);
            wavNearMiss = BuildSweepWav(520, 1180, 0.14, 0.24, false);
            wavDash = BuildSweepWav(980, 310, 0.18, 0.28, true);
            wavShield = BuildChordWav(new double[] { 440, 554.37, 659.25, 880 }, 0.22, 0.26);
            wavCrash = BuildCrashWav(0.32, 0.34);
            initialized = true;
        }

        public static void PlaySwitch() { PlayWav(wavSwitch, 35); }
        public static void PlayOrb() { PlayWav(wavOrb, 30); }
        public static void PlayNearMiss() { PlayWav(wavNearMiss, 60); }
        public static void PlayDash() { PlayWav(wavDash, 80); }
        public static void PlayShield() { PlayWav(wavShield, 80); }
        public static void PlayCrash() { PlayWav(wavCrash, 50); }

        private static void PlayWav(byte[] wavBytes, int minGapMs)
        {
            if (muted || wavBytes == null) return;
            DateTime now = DateTime.UtcNow;
            if ((now - lastPlayUtc).TotalMilliseconds < minGapMs) return;
            lastPlayUtc = now;

            try
            {
                MemoryStream ms = new MemoryStream(wavBytes, false);
                using (SoundPlayer sp = new SoundPlayer(ms))
                {
                    sp.Play();
                }
            }
            catch { }
        }

        private static byte[] BuildSweepWav(double f0, double f1, double sec, double gain, bool noisy)
        {
            int n = Math.Max(64, (int)(SampleRate * sec));
            short[] pcm = new short[n];
            Random rng = new Random(1337);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                double env = (1.0 - t) * Math.Min(1.0, t * 18.0);
                double freq = f0 + (f1 - f0) * t;
                phase += 2.0 * Math.PI * freq / SampleRate;
                double sig = Math.Sin(phase);
                if (noisy) sig = sig * 0.65 + (rng.NextDouble() * 2.0 - 1.0) * 0.35;
                pcm[i] = (short)(Math.Max(-1.0, Math.Min(1.0, sig * env * gain)) * 32760.0);
            }
            return EncodePcm16Mono(pcm);
        }

        private static byte[] BuildChordWav(double[] freqs, double sec, double gain)
        {
            int n = Math.Max(64, (int)(SampleRate * sec));
            short[] pcm = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double norm = (double)i / n;
                double env = Math.Pow(1.0 - norm, 1.4) * Math.Min(1.0, norm * 24.0);
                double sum = 0;
                for (int j = 0; j < freqs.Length; j++)
                {
                    sum += Math.Sin(2.0 * Math.PI * freqs[j] * t);
                }
                double val = (sum / freqs.Length) * env * gain;
                pcm[i] = (short)(Math.Max(-1.0, Math.Min(1.0, val)) * 32760.0);
            }
            return EncodePcm16Mono(pcm);
        }

        private static byte[] BuildCrashWav(double sec, double gain)
        {
            int n = Math.Max(64, (int)(SampleRate * sec));
            short[] pcm = new short[n];
            Random rng = new Random(99);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                double env = Math.Pow(1.0 - t, 1.8);
                double freq = 140.0 * (1.0 - 0.72 * t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                double sig = Math.Sin(phase) * 0.55 + noise * 0.45;
                pcm[i] = (short)(Math.Max(-1.0, Math.Min(1.0, sig * env * gain)) * 32760.0);
            }
            return EncodePcm16Mono(pcm);
        }

        private static byte[] EncodePcm16Mono(short[] pcm)
        {
            int dataBytes = pcm.Length * 2;
            using (MemoryStream ms = new MemoryStream(44 + dataBytes))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });
                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < pcm.Length; i++) bw.Write(pcm[i]);
                bw.Flush();
                return ms.ToArray();
            }
        }
    }
}
