using System;

namespace Brickora.ParallelFeedback
{
    /// <summary>Pure, allocation-free envelopes for short plastic interaction sounds.</summary>
    public static class FeedbackEnvelope
    {
        public enum Cue { Snap, Remove, Invalid, Complete }

        public static float Duration(Cue cue) => cue switch
        {
            Cue.Snap => 0.085f, Cue.Remove => 0.065f,
            Cue.Invalid => 0.12f, Cue.Complete => 0.36f,
            _ => throw new ArgumentOutOfRangeException(nameof(cue))
        };

        public static float Sample(Cue cue, int index, int sampleRate, uint seed)
        {
            if (sampleRate < 8000 || sampleRate > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            float duration = Duration(cue);
            if (index < 0 || index >= (int)(duration * sampleRate)) return 0;
            double t = (double)index / sampleRate;
            double fade = Math.Min(1, t / 0.0015) * Math.Min(1, (duration - t) / 0.008);
            uint hash;
            unchecked { hash = (uint)index + seed * 747796405u; hash ^= hash >> 16; hash *= 2246822519u; hash ^= hash >> 13; }
            double noise = (hash / (double)uint.MaxValue) * 2 - 1;
            double Tone(double hz) => Math.Sin(2 * Math.PI * hz * t);
            double value;
            switch (cue)
            {
                case Cue.Snap: value = 0.34 * noise * Math.Exp(-t * 160) + 0.35 * Tone(1700) * Math.Exp(-t * 75) + 0.15 * Tone(840) * Math.Exp(-t * 46); break;
                case Cue.Remove: value = 0.27 * noise * Math.Exp(-t * 135) + 0.25 * Tone(1050) * Math.Exp(-t * 78); break;
                case Cue.Invalid: value = 0.16 * Tone(260) * Math.Exp(-t * 28); break;
                case Cue.Complete: value = 0.14 * (Tone(523.25) + Tone(659.25) + Tone(783.99)) * Math.Exp(-t * 10); break;
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
            return (float)(fade * value);
        }
    }
}
