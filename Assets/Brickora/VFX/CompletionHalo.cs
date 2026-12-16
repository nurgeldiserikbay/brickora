using UnityEngine;

namespace Brickora
{
    // Optional celebration, independent of game state and camera.
    public sealed class CompletionHalo : MonoBehaviour
    {
        ContactPulse first,second;
        Vector3 center;
        float radius,delay;
        bool pending;
        public void Initialize(Material material,int layer)
        {
            if(first!=null)return;
            first=gameObject.AddComponent<ContactPulse>();
            second=gameObject.AddComponent<ContactPulse>();
            first.Initialize(material,layer);
            second.Initialize(material,layer);
        }
        public void Trigger(Vector3 worldCenter,float footprintRadius,bool reducedMotion)
        {
            Cancel();
            if(reducedMotion||first==null||!isActiveAndEnabled)return;
            center=worldCenter;
            radius=Mathf.Max(.15f,footprintRadius);
            first.Trigger(center,radius,false);
            delay=.12f;
            pending=true;
        }
        void Update()
        {
            if(!pending)return;
            delay-=Time.unscaledDeltaTime;
            if(delay>0)return;
            pending=false;
            second.Trigger(center,radius*1.12f,false);
        }
        public void Cancel()
        {
            pending=false;
            if(first!=null)first.Cancel();
            if(second!=null)second.Cancel();
        }
        void OnDisable()=>Cancel();
        void OnDestroy()
        {
            if(first!=null)Destroy(first);
            if(second!=null)Destroy(second);
        }
    }
}
