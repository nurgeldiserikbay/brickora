using System;
using UnityEngine;

namespace Brickora.ParallelFeedback
{
    public sealed class FeedbackClips : IDisposable
    {
        private readonly AudioClip[,] clips = new AudioClip[4, 4];
        private bool disposed;
        public AudioClip Get(FeedbackEnvelope.Cue cue, int variant = 0)
        {
            if (disposed) throw new ObjectDisposedException(nameof(FeedbackClips));
            int kind = (int)cue;
            if (kind < 0 || kind >= clips.GetLength(0)) throw new ArgumentOutOfRangeException(nameof(cue));
            if (variant < 0 || variant >= clips.GetLength(1)) throw new ArgumentOutOfRangeException(nameof(variant));
            if (clips[kind, variant] != null) return clips[kind, variant];
            const int rate = 48000;
            int count = Mathf.CeilToInt(FeedbackEnvelope.Duration(cue) * rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = FeedbackEnvelope.Sample(cue, i, rate, (uint)(variant + 1));
            var clip = AudioClip.Create($"Brickora-{cue}-{variant}", count, 1, rate, false);
            if (!clip.SetData(data, 0)) { UnityEngine.Object.Destroy(clip); throw new InvalidOperationException("Cannot initialize feedback clip"); }
            return clips[kind, variant] = clip;
        }
        // Call on the Unity main thread; the caller owns playback and volume settings.
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var clip in clips) if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
