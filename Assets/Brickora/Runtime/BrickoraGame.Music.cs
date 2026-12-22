using UnityEngine;

namespace Brickora
{
    // Quiet background music with its own switch, separate from brick sounds.
    // Resources/Audio/Music-1 and Music-2 take turns; without them there is no
    // music and no switch.
    public sealed partial class BrickoraGame
    {
        const string MusicKey="Brickora.Music";
        const float MusicLevel=.22f,MusicCrossfade=2f;
        static readonly float[] musicGain={.75f,1f}; // the first track is mastered louder
        bool music=true;readonly AudioClip[] musicClips=new AudioClip[2];float musicFade,musicDuckedUntil;
        readonly AudioSource[] musicSources=new AudioSource[2];int musicCurrent;

        void CreateMusic()
        {
            music=PlayerPrefs.GetInt(MusicKey,1)!=0;
            for(int i=0;i<2;i++)musicClips[i]=Resources.Load<AudioClip>("Audio/Music-"+(i+1));
        }
        bool HasMusic=>musicClips[0]!=null&&musicClips[1]!=null;
        void ToggleMusic(){music=!music;PlayerPrefs.SetInt(MusicKey,music?1:0);PlayerPrefs.Save();}
        void DuckMusic(float seconds)=>musicDuckedUntil=Time.unscaledTime+seconds;
        // The end of one track overlaps the start of the other, so there is no gap.
        void UpdateMusic()
        {
            if(!HasMusic)return;
            float target=!music?0f:Time.unscaledTime<musicDuckedUntil?.35f:1f;
            musicFade=Mathf.MoveTowards(musicFade,target,Mathf.Min(.1f,Time.unscaledDeltaTime)*(music?.8f:3f));
            if(musicFade<=0f){foreach(var s in musicSources)if(s!=null&&s.isPlaying)s.Pause();return;}
            for(int i=0;i<2;i++)if(musicSources[i]==null)
            {
                musicSources[i]=gameObject.AddComponent<AudioSource>();musicSources[i].playOnAwake=false;musicSources[i].clip=musicClips[i];musicSources[i].priority=0;
            }
            var now=musicSources[musicCurrent];
            if(!now.isPlaying)now.Play(); // starts, or resumes after a pause
            if(now.time>now.clip.length-MusicCrossfade)
            {
                musicCurrent=1-musicCurrent;now=musicSources[musicCurrent];now.Stop();now.time=0;now.Play();
            }
            for(int i=0;i<2;i++)
            {
                var s=musicSources[i];float t=s.time;
                float edge=i==musicCurrent?Mathf.Clamp01(t/MusicCrossfade):Mathf.Clamp01((s.clip.length-t)/MusicCrossfade);
                s.volume=MusicLevel*musicGain[i]*musicFade*Mathf.Sin(edge*Mathf.PI*.5f);
            }
        }
    }
}
