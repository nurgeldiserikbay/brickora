using System;
using System.Collections.Generic;
using UnityEngine;
using Brickora.Core;

namespace Brickora
{
    // A finished model comes to life: the train leaves the station, the duck
    // quacks, the rocket flies. Then the result slides in under it.
    //
    // To add a performance: write a method that moves `buildRoot` (Stand) or
    // single bricks (Actor) as a function of t, and name the levels that use it
    // in NamePerformances. Every frame starts from the resting model, so an act
    // never has to undo anything.
    public sealed partial class BrickoraGame
    {
        sealed class Actor
        {
            public Transform view;public Vector3 rest,center,size;public Quaternion turn;public SpatialPart part;
            public Vector3 model; // centre in the sample's own frame: x across, y up, front at -z
        }
        delegate void Act(float t);
        readonly List<Actor> actors=new List<Actor>();
        Act act;float actSeconds=2f,actTime,actBefore,actYaw,actPitch,actEdge;Vector3 actPivot,actFront,actSide;Quaternion actFacing=Quaternion.identity;Bounds actModel;
        static readonly int toySpin=Shader.PropertyToID("_ToySpin");

        // First match wins; words of the level's name, seconds, camera angle
        // away from the front.
        (string words,Act act,float seconds,float view)[] performances;
        void NamePerformances()=>performances=new (string,Act,float,float)[]
        {
            ("Train",ActTrain,6.2f,62),
            ("Truck,Car,Bus,Forklift,Rover",ActDrive,5.4f,62),
            ("Rocket,Pod",ActLaunch,5.6f,30),
            ("Duck",ActDuck,3.6f,40),
            ("Robot",ActRobot,3.8f,22),
            ("Sailboat,Ship",ActSail,4.4f,58),
            ("Butterfly",ActFlutter,4.4f,20),
            ("Plane",ActFlyBy,5f,60),
            ("Lighthouse,Observatory,Lamp,Signal",ActBeacon,4f,38),
            ("Caterpillar",ActCrawl,4f,48),
            ("Piano",ActPiano,3.6f,34),
            ("Windmill",ActMill,5f,24),
            ("Heart",ActHeart,3.2f,16),
            ("House,Cottage,Cabin,Chalet,Mug,Cake",ActSmoke,3.8f,38),
            ("Turtle,Giraffe,Panda,Penguin",ActWaddle,3.4f,40),
            ("Castle,Fortress,Tower,Gate,Rook,Pagoda,Pavilion",ActCastle,4f,38),
        };

        void BeginCelebration()
        {
            viewTouched=zoomTouched=false;celebrationStart=Time.unscaledTime;celebrationNotes=0;finishOpened=-1;StartAct();
        }
        void ReplayAct(){if(!completed||Celebrating||reducedMotion)return;CancelEffects();BeginCelebration();celebrationNotes=StarRating.Max;}
        void SkipCelebration(){StopAct();celebrationStart=Time.unscaledTime-actSeconds-.01f;}

        void StartAct()
        {
            StopAct();if(!SpatialMode||!completed||reducedMotion){actSeconds=0;return;}
            if(performances==null)NamePerformances();
            RefreshSpatialSnapshot();actModel=spatialTargetBounds;var box=spatialBuildBounds;actPivot=new Vector3(box.center.x,box.min.y,box.center.z);
            actFacing=SpatialDragProjection.LocalRotation(new SpatialPose(default,spatialGuide.FacingOf(spatialGuideState)));
            // A model may be built turned any way round; its front turns along.
            var front=actFacing*Vector3.back;front.y=0;if(front.sqrMagnitude<.2f)front=Vector3.back;actFront=front.normalized;actSide=Vector3.Cross(Vector3.up,actFront);
            if(spatialBuild.Parts.Count<=220)foreach(var part in spatialBuild.Parts)
            {
                var view=spatialViews.View(part.Id);if(view==null)continue;var b=SpatialBoundsOf(new[]{part});
                actors.Add(new Actor{view=view.transform,part=part,rest=SpatialDragProjection.LocalPosition(part.Pose),turn=SpatialDragProjection.LocalRotation(part.Pose),center=b.center,size=b.size,model=Quaternion.Inverse(actFacing)*(b.center-box.center)+actModel.center});
            }
            act=ActJoy;actSeconds=3f;float side=36;string name=levels[level].Name;
            foreach(var p in performances)
            {
                if(!Array.Exists(p.words.Split(','),name.Contains))continue;
                act=p.act;actSeconds=p.seconds;side=p.view;break;
            }
            // From whichever side is closer to where the player is looking.
            float facing=Mathf.Atan2(-actFront.x,-actFront.z)*Mathf.Rad2Deg,one=facing+side,other=facing-side;
            actYaw=Mathf.Abs(Mathf.DeltaAngle(yaw,one))<=Mathf.Abs(Mathf.DeltaAngle(yaw,other))+30?one:other;actPitch=side>50?17:22;
            actBefore=-1;actTime=0;
        }
        void StopAct()
        {
            if(act==null&&actors.Count==0)return;act=null;ResetAct();actors.Clear();Shader.SetGlobalFloat(toySpin,0);if(SpatialMode)RestoreSpatialMaterials();
        }
        void ResetAct()
        {
            buildRoot.localPosition=Vector3.zero;buildRoot.localRotation=Quaternion.identity;buildRoot.localScale=Vector3.one;
            foreach(var a in actors)if(a.view!=null){a.view.localPosition=a.rest;a.view.localRotation=a.turn;}
        }
        void UpdateAct()
        {
            if(!completed||!SpatialMode||!buildCamera.enabled){StopAct();return;}
            float dt=Time.unscaledDeltaTime,since=Time.unscaledTime-celebrationStart;bool free=!viewTouched&&!dragging&&!pinching;
            if(act!=null&&since>=actSeconds)StopAct();
            if(act!=null)
            {
                actTime=since;ResetAct();actEdge=buildCamera.orthographicSize*Screen.width/Mathf.Max(1,Screen.height);act(since);actBefore=since;
                if(free){float k=1f-Mathf.Exp(-2.6f*dt);yaw=Mathf.LerpAngle(yaw,actYaw,k);pitch=Mathf.Lerp(pitch,actPitch,k);}
            }
            // Then the model turns slowly over the result, until a finger takes it.
            else if(free&&!reducedMotion&&!showcase){yaw=Mathf.Repeat(yaw+dt*11f,360);pitch=Mathf.Lerp(pitch,24,1f-Mathf.Exp(-1.5f*dt));}
        }

        // -------- tools of the trade --------
        bool At(float time)=>actBefore<time&&actTime>=time;
        // True again and again between two moments, every `step` seconds.
        bool Every(float from,float to,float step)=>actTime>=from&&actTime<=to&&Mathf.Floor((actTime-from)/step)!=Mathf.Floor((actBefore-from)/step);
        static float Glide01(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Bump(float a,float b,float t)=>Mathf.Sin(Mathf.InverseLerp(a,b,t)*Mathf.PI);
        void Stand(Vector3 offset,Quaternion turn,float stretch=0,float size=1)
        {
            var scale=new Vector3(1f-stretch*.5f,1f+stretch,1f-stretch*.5f)*size;buildRoot.localScale=scale;buildRoot.localRotation=turn;
            buildRoot.localPosition=actPivot-turn*Vector3.Scale(scale,actPivot)+offset;
        }
        Quaternion Roll(float degrees)=>Quaternion.AngleAxis(degrees,actFront);
        Quaternion Nod(float degrees)=>Quaternion.AngleAxis(degrees,actSide);
        // The click of the last brick runs through the whole model.
        static float Squash(float t)=>t<.55f?-.10f*Mathf.Sin(t/.55f*Mathf.PI*2.5f)*(1f-t/.55f):0;
        static float Settle(float t,float speed)=>t<0?0:Mathf.Sin(t*speed)*Mathf.Exp(-t*5f);
        static void Around(Actor a,Vector3 pivot,Vector3 axis,float degrees)
        {
            var q=Quaternion.AngleAxis(degrees,axis);a.view.localPosition=pivot+q*(a.view.localPosition-pivot);a.view.localRotation=q*a.view.localRotation;
        }
        Actor Top(Predicate<Actor> which=null)
        {
            Actor best=null;foreach(var a in actors)if((which==null||which(a))&&(best==null||a.center.y+a.size.y*.5f>best.center.y+best.size.y*.5f))best=a;return best;
        }
        Vector3 TopPoint(Actor a)=>buildRoot.TransformPoint(a!=null?a.center+Vector3.up*(a.size.y*.5f+.1f):new Vector3(actPivot.x,spatialBuildBounds.max.y,actPivot.z));
        Material[] partyColours;
        void Confetti(float share=1f)
        {
            if(partyColours==null)partyColours=new[]{materials[Ink.Red],materials[Ink.Yellow],materials[Ink.Azure],materials[Ink.Lime],materials[Ink.Orange],materials[Ink.Pink],materials[Ink.White],materials[Ink.Purple]};
            burst.Fountain(buildRoot.TransformPoint(spatialBuildBounds.center),spatialBuildBounds.size.magnitude,partyColours,Mathf.RoundToInt(Mathf.Clamp(34+TargetCount*.6f,40,140)*share));
        }
        void Thud(){Voice("step",.6f,.6f);if(contactPulse!=null)contactPulse.Trigger(actPivot,spatialBuildBounds.extents.magnitude,false);if(haptics)HapticFeedback.Snap();}

        // -------- performances --------
        void ActJoy(float t)
        {
            // Hop with a full turn, then the bricks ripple from the ground up.
            Stand(Vector3.up*Bump(.5f,1.25f,t)*1.1f,Quaternion.AngleAxis(360*Glide01(.5f,1.35f,t),Vector3.up),Squash(t)-.09f*Bump(1.25f,1.55f,t));
            if(At(1.25f)){Confetti();Thud();}
            Ripple(t,1.7f,.16f);
        }
        void Ripple(float t,float from,float height)
        {
            float low=spatialBuildBounds.min.y,tall=Mathf.Max(.5f,spatialBuildBounds.size.y);
            foreach(var a in actors)
            {
                float h=(a.center.y-low)/tall,at=from+h*.55f;a.view.localPosition+=Vector3.up*Bump(at,at+.4f,t)*height*(1f+h);
            }
        }
        // Off to the side, and home again from the other one.
        float Trip(float t,float go,float gone,float back,float home)
        {
            float far=actEdge*1.25f+spatialBuildBounds.size.magnitude;
            if(t<go||t>=home)return 0;if(t<gone){float k=(t-go)/(gone-go);return far*k*k*k;}if(t<back)return far;
            float b=1f-(t-back)/(home-back);return -far*b*b*b;
        }
        static void Wheels(float distance)=>Shader.SetGlobalFloat(toySpin,-distance/.42f);
        void ActTrain(float t)
        {
            float s=Trip(t,1.15f,3f,3.1f,5.1f);Wheels(s);
            bool rolling=t>1.15f&&t<5.1f;float speed=t<1.15f?0:t<3f?Mathf.InverseLerp(1.15f,2.6f,t):1f-Mathf.InverseLerp(3.4f,5.1f,t);
            float shake=rolling?Mathf.Abs(Mathf.Sin(t*13f))*.04f*speed:t>.55f&&t<1.15f?Mathf.Sin(t*50f)*.012f:0;
            Stand(actFront*s+Vector3.up*shake,Nod(rolling?-1.5f*speed:-3f*Settle(t-5.1f,14f)),Squash(t));
            var stack=Top(a=>a.model.z<actModel.center.z);
            if(At(.45f)||At(3.5f))Voice("whistle",.5f);
            if(Every(.55f,5.6f,Mathf.Lerp(.34f,.11f,Mathf.Round(speed*3f)/3f)))puffs.Smoke(TopPoint(stack),Vector3.up*1.5f-actFront*speed*1.2f+UnityEngine.Random.insideUnitSphere*.3f,smokeMaterial,UnityEngine.Random.Range(.36f,.5f),1.25f);
            if(Every(1f,5.2f,Mathf.Lerp(.36f,.15f,Mathf.Round(speed*3f)/3f)))Voice("chuff",.32f,.85f+speed*.3f);
            if(At(5.15f))Confetti();
        }
        void ActDrive(float t)
        {
            float s=Trip(t,1f,2.5f,2.6f,4.3f);Wheels(s);
            float lean=5f*Bump(.75f,1.4f,t)+(t<4.3f?-3f*Glide01(3.7f,4.2f,t):-4f*Mathf.Cos((t-4.3f)*13f)*Mathf.Exp(-(t-4.3f)*5f));
            Stand(actFront*s+Vector3.up*(t>1f&&t<4.3f?Mathf.Abs(Mathf.Sin(t*17f))*.05f:0),Nod(lean),Squash(t));
            if(At(.5f)||At(.68f))Voice("horn",.34f);if(At(1.05f)||At(2.7f))Voice("engine",.4f);
            if(Every(1f,2f,.07f)||Every(3.8f,4.35f,.07f))
            {
                var at=buildRoot.TransformPoint(actPivot-actFront*spatialBuildBounds.extents.z*.8f+actSide*UnityEngine.Random.Range(-.7f,.7f));puffs.Smoke(at,-actFront*1.6f+Vector3.up*.5f,smokeMaterial,.24f,.6f);
            }
            if(At(4.35f))Confetti();
        }
        void ActLaunch(float t)
        {
            float up=buildCamera.orthographicSize*2f+spatialBuildBounds.size.y*1.5f,h=0;
            if(t>=4.7f||t<1.3f)h=0;else if(t<2.9f){float k=(t-1.3f)/1.6f;h=up*k*k*k;}else{float k=1f-Mathf.InverseLerp(3.1f,4.7f,t);h=up*k*k;}
            float shake=t>.5f&&t<1.7f||t>4f&&t<4.7f?.035f:0;var jitter=new Vector3(Mathf.Sin(t*71f),0,Mathf.Sin(t*83f))*shake;
            Stand(jitter+Vector3.up*h,Quaternion.AngleAxis(Glide01(1.3f,4.7f,t)*360,Vector3.up),Squash(t)-.10f*Settle(t-4.7f,15f));
            if(At(.6f))Voice("rocket",.5f);
            var foot=buildRoot.TransformPoint(actPivot);float wide=Mathf.Min(1.2f,spatialBuildBounds.extents.x*.6f);
            if(h<up*.95f&&Every(.55f,4.7f,.035f))
            {
                var side=UnityEngine.Random.insideUnitSphere*wide*.5f;side.y=0;
                burst.Emit(foot+side,Vector3.down*3f+side*2f,materials[UnityEngine.Random.value<.5f?Ink.Orange:Ink.Yellow],.3f,.34f,0,0,0,Vector3.one);
                if(h<2.5f){var out_=UnityEngine.Random.insideUnitSphere;out_.y=0;puffs.Smoke(new Vector3(foot.x,actPivot.y+.1f,foot.z)+out_*wide,out_.normalized*2.4f+Vector3.up*.3f,smokeMaterial,.55f,1f);}
            }
            if(At(4.75f)){Confetti();Thud();}
        }
        // 0..1..0 envelope of the middle part of an act.
        static float During(float from,float to,float t)=>Mathf.Clamp01((t-from)*4f)*Mathf.Clamp01((to-t)*3f);
        void ActDuck(float t)
        {
            float on=During(.55f,3.1f,t),step=(t-.55f)*7.2f;
            Stand(Vector3.up*Mathf.Abs(Mathf.Sin(step))*.22f*on+actFront*Mathf.Sin((t-.55f)*1.24f)*.8f*on,Roll(Mathf.Sin(step)*11f*on)*Quaternion.AngleAxis(Mathf.Sin((t-.55f)*2.5f)*14f*on,Vector3.up),Squash(t));
            if(At(.85f)||At(1.12f)||At(2.2f))Voice("quack",.5f,UnityEngine.Random.Range(.95f,1.08f));
            if(At(1.3f))Confetti(.8f);if(At(2.6f))Confetti(.5f);
        }
        void ActWaddle(float t)
        {
            float on=During(.55f,3f,t),step=(t-.55f)*6f;
            Stand(Vector3.up*Mathf.Abs(Mathf.Sin(step))*.14f*on+actFront*Mathf.Sin((t-.55f)*1.28f)*.7f*on,Roll(Mathf.Sin(step)*7f*on),Squash(t));
            if(Every(.6f,2.9f,.52f))Voice("step",.3f,UnityEngine.Random.Range(.9f,1.2f));if(At(1.4f))Confetti();
        }
        // The sails: whatever hangs in front of the tower, off the ground.
        void ActMill(float t)
        {
            Stand(Vector3.zero,Quaternion.identity,Squash(t));
            var sails=Cast(a=>a.model.z<actModel.min.z+.6f&&a.model.y>actModel.min.y+.8f);if(sails.Count<2){ActJoy(t);return;}
            Actor bar=sails[0];foreach(var a in sails)if(new Vector2(a.size.x,a.size.z).sqrMagnitude>new Vector2(bar.size.x,bar.size.z).sqrMagnitude)bar=a;
            float k=Mathf.InverseLerp(.6f,4.6f,t),degrees=720f*k*k*(3f-2f*k);foreach(var a in sails)Around(a,bar.center,actFront,degrees);
            if(Every(.9f,4.2f,.36f))Voice("flap",.3f,UnityEngine.Random.Range(.8f,1f));if(At(1.6f))Confetti();if(At(4.55f))Confetti(.5f);
        }
        List<Actor> cast;Act castFor;
        // The bricks an act singles out, found once per performance.
        List<Actor> Cast(Predicate<Actor> which)
        {
            if(castFor!=act||At(0))(cast,castFor)=(actors.FindAll(which),act);return cast;
        }
        void ActRobot(float t)
        {
            float wide=actModel.extents.x,low=actModel.min.y,tall=actModel.size.y;
            Stand(Vector3.up*(Bump(.5f,.85f,t)+Bump(2.7f,3.1f,t))*.5f,Roll(Mathf.Sin((t-.55f)*5f)*3f*During(.55f,3.3f,t)),Squash(t));
            var arms=Cast(a=>Mathf.Abs(a.model.x-actModel.center.x)>.6f&&Mathf.Abs(a.model.x-actModel.center.x)+Mathf.Abs((Quaternion.Inverse(actFacing)*a.size).x)*.5f>wide*.92f&&a.model.y>low+tall*.15f&&a.model.y<low+tall*.75f);
            if(arms.Count<=14)foreach(var a in arms)
            {
                bool right=a.model.x>actModel.center.x;float inner=right?-1:1;
                float lift=right?Glide01(.7f,1.1f,t)*(1f-Glide01(2.9f,3.3f,t)):Bump(2.6f,3.3f,t),angle=lift*(128f+(right?Mathf.Sin(t*15f)*17f:0));
                Around(a,a.center+actFacing*new Vector3(inner*.35f,.25f,0),actFacing*Vector3.forward,right?angle:-angle);
            }
            if(At(.8f))Voice("beep",.3f,1);if(At(1f))Voice("beep",.3f,1.5f);if(At(1.2f))Voice("beep",.3f,1.25f);if(At(2.75f))Voice("beep",.3f,2f);if(At(1.5f))Confetti();
        }
        void ActSail(float t)
        {
            float on=Mathf.Clamp01((t-.4f)*1.6f)*Mathf.Clamp01((4.2f-t)*1.6f);
            Stand(Vector3.up*(.25f+.22f*Mathf.Sin(t*2.9f))*on+actFront*Mathf.Sin((t-.4f)*1.65f)*actEdge*.32f*on,Roll(Mathf.Sin(t*2.3f)*9f*on)*Nod(Mathf.Cos(t*2.9f)*6f*on),Squash(t));
            if(Every(.5f,3.9f,.05f))
            {
                var at=buildRoot.TransformPoint(actPivot+actFront*UnityEngine.Random.Range(-1f,1f)*spatialBuildBounds.extents.z);at.y=actPivot.y;var side=actSide*(UnityEngine.Random.value<.5f?1:-1);
                burst.Emit(at+side*.7f,side*1.7f+Vector3.up*2.4f,materials[UnityEngine.Random.value<.4f?Ink.White:Ink.Azure],.15f,.6f,0,9f,0,Vector3.one);
            }
            if(At(.6f)||At(2.4f))Voice("splash",.4f);if(At(1.1f))Voice("horn",.3f,.6f);if(At(3.4f))Confetti();
        }
        void ActFlutter(float t)
        {
            float on=Glide01(.5f,1f,t)*(1f-Glide01(3.4f,4f,t)),flap=(Mathf.Sin(t*13f)*38f+12f)*on;
            Stand(Vector3.up*(1.1f+.3f*Mathf.Sin(t*2.6f))*on+(actSide*Mathf.Sin(t*2f)*.9f+actFront*Mathf.Cos(t*2f)*.5f)*on,Quaternion.AngleAxis(Mathf.Sin(t*2f)*24f*on,Vector3.up)*Nod(16f*on),Squash(t));
            foreach(var a in actors)
            {
                float side=a.model.x-actModel.center.x;if(Mathf.Abs(side)<.55f)continue;
                var hinge=actPivot+actFacing*new Vector3(Mathf.Sign(side)*.5f,0,0);hinge.y=spatialBuildBounds.min.y+.2f;Around(a,hinge,actFacing*Vector3.forward,side>0?flap:-flap);
            }
            if(Every(.7f,3.6f,.24f))Voice("flap",.2f,UnityEngine.Random.Range(.9f,1.15f));if(At(1.5f))Confetti();
        }
        void ActFlyBy(float t)
        {
            float s=Trip(t,1f,2.4f,2.5f,4.2f),up=(t<2.45f?Glide01(1.2f,2.4f,t):1f-Glide01(2.6f,4.1f,t))*2.5f;Wheels(s);
            Stand(actFront*s+Vector3.up*up,Roll(Mathf.Sin(t*3f)*6f*Mathf.Clamp01(up))*Nod(t>1.2f&&t<2.4f?-9f:0),Squash(t));
            foreach(var a in Cast(a=>a.model.z<actModel.min.z+.4f))Around(a,a.center,actFront,t*1400f);
            if(At(.6f))Voice("engine",.4f,1.3f);if(At(4.2f)){Confetti();Thud();}
        }
        void ActBeacon(float t)
        {
            Stand(Vector3.up*Bump(.5f,.9f,t)*.4f,Quaternion.identity,Squash(t));
            float from=spatialBuildBounds.min.y+spatialBuildBounds.size.y*.72f,turn=Glide01(.9f,3.4f,t)*720f;bool lit=t>.9f&&t<3.6f&&Mathf.Repeat(t,.7f)<.42f;
            foreach(var a in actors)
            {
                if(a.center.y<from)continue;Around(a,actPivot,Vector3.up,turn);string kind=a.part.Definition.Key;
                if(kind=="Lamp"||kind=="Eye")spatialViews.SetMaterial(a.part.Id,lit?GhostMaterial(Ink.Yellow):materials[a.part.Ink]);
            }
            if(Every(.95f,3.3f,.7f))Voice("beep",.22f,.75f);if(At(1.6f))Confetti();
        }
        void ActCrawl(float t)
        {
            float on=During(.55f,3.6f,t),length=Mathf.Max(1f,actModel.size.z);Stand(actFront*Mathf.Sin((t-.55f)*2.05f)*1.1f*on,Quaternion.identity,Squash(t));
            foreach(var a in actors)a.view.localPosition+=Vector3.up*Mathf.Max(0,Mathf.Sin(t*8.5f+(a.model.z-actModel.min.z)/length*7.5f))*.34f*on;
            if(Every(.6f,3.4f,.37f))Voice("step",.28f,UnityEngine.Random.Range(1.1f,1.5f));if(At(1.5f))Confetti();
        }
        static readonly int[] pianoTune={0,4,7,12,7,4,9,14,12};
        void ActPiano(float t)
        {
            Stand(Vector3.up*Mathf.Abs(Mathf.Sin((t-.5f)*5.6f))*.09f*During(.5f,3f,t),Quaternion.identity,Squash(t));
            for(int i=0;i<pianoTune.Length;i++)
            {
                float at=.6f+i*.25f;if(!At(at))continue;ChimeNote(pianoTune[i],.5f);
                burst.Emit(TopPoint(Top()),Vector3.up*3.4f+UnityEngine.Random.insideUnitSphere*1.6f,materials[(Ink)(i%6)],.22f,1f,.6f,2.5f,0,Vector3.one);
            }
            var keys=Cast(a=>a.size.y<.4f&&a.model.z<actModel.center.z);
            for(int i=0;i<pianoTune.Length&&keys.Count>0;i++){float at=.6f+i*.25f;keys[i%keys.Count].view.localPosition+=Vector3.down*.07f*Bump(at,at+.2f,t);}
            if(At(2.9f))Confetti();
        }
        static readonly float[] beats={.6f,.85f,1.5f,1.75f,2.4f,2.65f};
        void ActHeart(float t)
        {
            float beat=0;foreach(float at in beats){beat+=Bump(at,at+.24f,t)*.13f;if(At(at))Voice("step",.45f,.55f);}
            Stand(Vector3.up*beat*2f,Roll(Mathf.Sin(t*3f)*3f),Squash(t),1f+beat);
            if(At(.9f)||At(1.8f)||At(2.7f))Confetti(.5f);
        }
        void ActSmoke(float t)
        {
            Stand(Vector3.up*(Bump(.5f,.85f,t)*.35f+Bump(2.7f,3.1f,t)*.45f),Quaternion.identity,Squash(t)-.08f*Bump(.85f,1.2f,t));
            string name=levels[level].Name;var chimney=name.Contains("Mug")||name.Contains("Cake")?null:Top();
            if(Every(.7f,3.6f,.17f))puffs.Smoke(TopPoint(chimney)+UnityEngine.Random.insideUnitSphere*.12f,Vector3.up*1.3f+actSide*.5f,smokeMaterial,UnityEngine.Random.Range(.28f,.42f),1.3f);
            Ripple(t,1.3f,.14f);if(At(.7f))Voice("step",.4f,.8f);if(At(1.6f))Confetti();
        }
        void ActCastle(float t)
        {
            // Every column stretches in turn, then the pointed roofs salute.
            Stand(Vector3.zero,Quaternion.identity,Squash(t));float reach=Mathf.Max(1f,actModel.size.x),low=spatialBuildBounds.min.y,tall=Mathf.Max(1f,spatialBuildBounds.size.y);
            foreach(var a in actors)
            {
                float across=(a.model.x-actModel.min.x)/reach,at=.7f+across*.9f;a.view.localPosition+=Vector3.up*Bump(at,at+.5f,t)*(a.center.y-low)/tall*.5f;
                if(!a.part.Definition.Key.StartsWith("Cone")&&a.center.y+a.size.y*.5f<spatialBuildBounds.max.y-.05f)continue;
                float up=2.1f+across*.35f;a.view.localPosition+=Vector3.up*Bump(up,up+.6f,t)*1.1f;Around(a,new Vector3(a.center.x,0,a.center.z),Vector3.up,Glide01(up,up+.6f,t)*360f);
            }
            if(actors.Count==0)Stand(Vector3.up*Bump(.7f,1.2f,t)*spatialBuildBounds.size.y*.12f,Quaternion.identity,-.05f*Bump(1.2f,1.5f,t));
            if(At(.7f))Voice("fanfare",.42f);if(At(2.2f))Confetti();if(At(2.9f))Confetti(.6f);
        }

        // ---------------------------------------------------------------
        // Voices: short sounds made in code, so no recordings are needed
        // ---------------------------------------------------------------
        readonly Dictionary<string,AudioClip> voices=new Dictionary<string,AudioClip>();AudioSource voiceSource;
        void Voice(string name,float gain,float speed=1f)
        {
            if(!sound||volume<=0)return;
            if(voiceSource==null){voiceSource=gameObject.AddComponent<AudioSource>();voiceSource.playOnAwake=false;}
            if(!voices.TryGetValue(name,out var clip))voices[name]=clip=MakeVoice(name);
            voiceSource.pitch=speed;voiceSource.PlayOneShot(clip,gain*volume);
        }
        static float VoiceSeconds(string name)
        {
            switch(name){case "whistle":return .95f;case "rocket":return 3.6f;case "engine":return 1.5f;case "splash":return .9f;case "fanfare":return 1.1f;case "quack":return .2f;default:return .16f;}
        }
        static AudioClip MakeVoice(string name)
        {
            const int rate=32000;const float tau=Mathf.PI*2f;float seconds=VoiceSeconds(name);
            var data=new float[(int)(rate*seconds)];var noise=new System.Random(7);float low=0,band=0,phase=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate,k=t/seconds,hiss=(float)noise.NextDouble()*2f-1f,v=0,env=Mathf.Clamp01(t/.004f)*Mathf.Clamp01((seconds-t)/.02f);
                float Tone(float hz)=>Mathf.Sin(tau*hz*t);
                switch(name)
                {
                    case "whistle":env*=Mathf.Clamp01(t/.06f)*Mathf.Clamp01((seconds-t)/.25f);phase+=(1f-.05f*Mathf.Exp(-t*18f))/rate;v=.26f*(Mathf.Sin(tau*587f*phase)+Mathf.Sin(tau*740f*phase)+.8f*Mathf.Sin(tau*880f*phase))+.05f*hiss;break;
                    case "chuff":low+=(hiss-low)*.22f;v=low*1.5f*Mathf.Exp(-t*22f);break;
                    case "horn":v=.4f*(Tone(440)+Tone(554)+.4f*Tone(880));break;
                    case "engine":{phase+=Mathf.Lerp(62,150,Mathf.Sin(k*Mathf.PI*.5f))/rate;float saw=2f*(phase-Mathf.Floor(phase))-1f;low+=(saw-low)*.12f;v=low*1.1f;env*=Mathf.Clamp01((seconds-t)/.7f);break;}
                    case "rocket":low+=(hiss-low)*.07f;v=low*2.4f*Mathf.Clamp01(t/.5f);env*=Mathf.Clamp01((seconds-t)/2f);break;
                    case "quack":{phase+=Mathf.Lerp(420,270,k)/rate;float saw=2f*(phase-Mathf.Floor(phase))-1f;band+=(saw-band)*.32f;low+=(band-low)*.32f;v=(band-low)*2.6f*Mathf.Sin(Mathf.Clamp01(k*1.15f)*Mathf.PI);break;}
                    case "beep":v=.5f*Tone(720)+.12f*Tone(1440);env*=Mathf.Exp(-t*9f);break;
                    case "splash":low+=(hiss-low)*.3f;v=low*.9f*Mathf.Sin(k*Mathf.PI)*Mathf.Sin(k*Mathf.PI);break;
                    case "flap":low+=(hiss-low)*.14f;v=low*2f*Mathf.Sin(k*Mathf.PI);break;
                    case "fanfare":{int n=Mathf.Min(3,(int)(t/.18f));float hz=n==0?392f:n==1?523f:n==2?659f:784f,local=t-n*.18f;for(int h=1;h<6;h++)v+=Tone(hz*h)/h*.3f;env*=Mathf.Clamp01(local/.012f)*Mathf.Exp(-local*(n==3?2.6f:5f));break;}
                    default:phase+=Mathf.Lerp(210,90,Mathf.Clamp01(t/.05f))/rate;v=.9f*Mathf.Sin(tau*phase)*Mathf.Exp(-t*30f)+hiss*.12f*Mathf.Exp(-t*90f);break;
                }
                data[i]=Mathf.Clamp(v*env,-1f,1f);
            }
            var clip=AudioClip.Create("Brickora "+name,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
    }
}
