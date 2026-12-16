using System;

namespace Brickora.ParallelFeedback
{
    // Production successor to PR #1: deterministic original synthesis, no external assets.
    public static class FeedbackEnvelope
    {
        public enum Cue { Snap, Remove, Invalid, Complete, SnapHeavy, SnapPlate, Select, Rotate }
        public static float Duration(Cue cue) => cue switch
        {
            Cue.Snap => .085f, Cue.SnapHeavy => .115f, Cue.SnapPlate => .065f,
            Cue.Remove => .075f, Cue.Invalid => .12f, Cue.Complete => .72f,
            Cue.Select => .045f, Cue.Rotate => .055f,
            _ => throw new ArgumentOutOfRangeException(nameof(cue))
        };
        public static float Sample(Cue cue,int index,int sampleRate,uint seed)
        {
            if(sampleRate<8000 || sampleRate>192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            double duration=Duration(cue), t=(double)index/sampleRate;
            if(index<0 || index >= Math.Ceiling(duration*sampleRate)) return 0;
            double fade=Math.Min(1,t/.0015)*Math.Max(0,Math.Min(1,(duration-t)/.008));
            // Short, sample-rate independent smoothing of the contact noise.
            // Keep the attack crisp while reducing brittle high-frequency hiss.
            int stride=Math.Max(1,(int)Math.Round(sampleRate/12000.0));
            int cell=index/stride;
            double phase=(index%stride)/(double)stride;
            double weight=phase*phase*(3-2*phase);
            double a=Noise(cell,seed),b=Noise(cell+1,seed);
            double noise=.30*Noise(index,seed^0x9E3779B9u)+.70*(a+(b-a)*weight);
            double shift=((seed%7)-3.0)*19;
            double Tone(double hz)=>Math.Sin(2*Math.PI*(hz+shift)*t);
            double Plastic(double hz,double decay,double gain)
                => gain*(.30*noise*Math.Exp(-t*240)+.36*Tone(hz)*Math.Exp(-t*decay)+.18*Tone(hz*2.31)*Math.Exp(-t*(decay+75)));
            double value;
            switch(cue)
            {
                case Cue.Snap: value=Plastic(850,92,1); break;
                case Cue.SnapHeavy: value=Plastic(460,61,1); break;
                case Cue.SnapPlate: value=Plastic(1420,145,.86); break;
                case Cue.Remove: value=Plastic(1050,110,.72); break;
                case Cue.Select: value=Plastic(1800,220,.38); break;
                case Cue.Rotate: value=Plastic(1150,150,.52); break;
                case Cue.Invalid: value=.13*Tone(260)*Math.Exp(-t*28); break;
                case Cue.Complete:
                    value=Note(t,523.25)+Note(t-.09,659.25)+Note(t-.18,783.99)+Note(t-.27,1046.5);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
            return (float)(fade*value);
        }
        static double Noise(int index,uint seed)
        {
            uint hash;
            unchecked { hash=(uint)index+seed*747796405u; hash^=hash>>16; hash*=2246822519u; hash^=hash>>13; }
            return hash/(double)uint.MaxValue*2-1;
        }
        static double Note(double t,double hz)
        {
            if(t<0 || t>.45)return 0;
            double envelope=Math.Min(1,t/.016)*Math.Exp(-t*10)*Math.Min(1,(.45-t)/.04);
            return .13*envelope*(Math.Sin(2*Math.PI*hz*t)+.14*Math.Sin(4*Math.PI*hz*t));
        }
    }
}
