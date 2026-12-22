using System;
using UnityEngine;

namespace Brickora.ParallelFeedback
{
    // One bank per game instance. Main thread only; caller owns the AudioSource.
    public sealed class FeedbackClips : IDisposable
    {
        const int Variants=4, Rate=48000;
        readonly AudioClip[,] clips=new AudioClip[8,Variants];
        readonly bool[,] recorded=new bool[8,Variants];
        readonly int[] previous={-1,-1,-1,-1,-1,-1,-1,-1};
        bool disposed;
        public static FeedbackEnvelope.Cue ForSnap(int width,int depth,int layers)
            => layers==1?FeedbackEnvelope.Cue.SnapPlate:
                width*depth>=6?FeedbackEnvelope.Cue.SnapHeavy:FeedbackEnvelope.Cue.Snap;
        public AudioClip Get(FeedbackEnvelope.Cue cue,int variant=0)
        {
            if(disposed)throw new ObjectDisposedException(nameof(FeedbackClips));
            int kind=(int)cue;
            if(kind<0||kind>=clips.GetLength(0))throw new ArgumentOutOfRangeException(nameof(cue));
            if(variant<0||variant>=Variants)throw new ArgumentOutOfRangeException(nameof(variant));
            if(clips[kind,variant]!=null)return clips[kind,variant];
            // A recording wins; every other sound is synthesized.
            var asset=Resources.Load<AudioClip>($"Audio/{cue}-{variant}");
            if(asset!=null){recorded[kind,variant]=true;return clips[kind,variant]=asset;}
            int count=Mathf.CeilToInt(FeedbackEnvelope.Duration(cue)*Rate);
            var data=new float[count];
            for(int i=0;i<count;i++)data[i]=FeedbackEnvelope.Sample(cue,i,Rate,(uint)(variant+1));
            var clip=AudioClip.Create($"Brickora-{cue}-{variant}",count,1,Rate,false);
            if(!clip.SetData(data,0)){UnityEngine.Object.Destroy(clip);throw new InvalidOperationException("Cannot initialize feedback clip");}
            return clips[kind,variant]=clip;
        }
        // Prewarm during loading, not during a placement animation.
        public void Warmup()
        {
            for(int k=0;k<clips.GetLength(0);k++)
                for(int v=0;v<(k==(int)FeedbackEnvelope.Cue.Complete?1:Variants);v++)
                    Get((FeedbackEnvelope.Cue)k,v);
        }
        public void Play(AudioSource source,FeedbackEnvelope.Cue cue,bool enabled,float volume)
        {
            if(disposed)throw new ObjectDisposedException(nameof(FeedbackClips));
            if(!enabled||source==null||!(volume>0))return;
            int kind=(int)cue;
            if(kind<0||kind>=previous.Length)throw new ArgumentOutOfRangeException(nameof(cue));
            int last=previous[kind];
            int next=cue==FeedbackEnvelope.Cue.Complete?0:UnityEngine.Random.Range(0,last<0?Variants:Variants-1);
            if(cue!=FeedbackEnvelope.Cue.Complete&&last>=0&&next>=last)next++;
            previous[kind]=next;
            source.PlayOneShot(Get(cue,next),Mathf.Clamp01(volume));
        }
        // Stop the owning source before disposing; do not destroy its GameObject.
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            for(int k=0;k<clips.GetLength(0);k++)
                for(int v=0;v<Variants;v++)
                    if(clips[k,v]!=null&&!recorded[k,v])UnityEngine.Object.Destroy(clips[k,v]);
        }
    }
}
