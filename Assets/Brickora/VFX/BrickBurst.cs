using UnityEngine;

namespace Brickora
{
    // Pooled chips and puffs in the bricks' own plastic: confetti, sparks at a
    // snap, smoke and splashes. The project has no particle module, and a fixed
    // pool allocates nothing while playing.
    public sealed class BrickBurst : MonoBehaviour
    {
        struct Chip{public Transform view;public Renderer renderer;public Vector3 velocity,spin,shape;public float life,age,size,drag,fall,grow;}
        Chip[] chips;int next;bool ready;

        public void Initialize(Mesh mesh,int layer,int capacity)
        {
            if(ready||mesh==null)return;ready=true;chips=new Chip[capacity];
            var pool=new GameObject("Burst pool").transform;pool.SetParent(transform,false);
            for(int i=0;i<capacity;i++)
            {
                var chip=new GameObject("Chip");chip.layer=layer;chip.transform.SetParent(pool,false);
                chip.AddComponent<MeshFilter>().sharedMesh=mesh;var r=chip.AddComponent<MeshRenderer>();
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;
                chips[i]=new Chip{view=chip.transform,renderer=r};
            }
        }
        static readonly Vector3 flat=new Vector3(1f,.45f,1f);
        // A little ring around a brick that just clicked in.
        public void Puff(Vector3 center,float radius,Material material,int count)
        {
            for(int i=0;i<count;i++)
            {
                float a=(i+Random.value*.6f)*Mathf.PI*2f/count;var out_=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                Emit(center+out_*radius*.85f,out_*Random.Range(1.4f,2.6f)+Vector3.up*Random.Range(1.6f,3.2f),material,Random.Range(.07f,.13f),Random.Range(.35f,.6f),0f,9f,0,flat);
            }
        }
        // A fountain of colours over the finished model.
        public void Fountain(Vector3 center,float extent,Material[] palette,int count)
        {
            float power=Mathf.Sqrt(Mathf.Max(2f,extent));
            for(int i=0;i<count;i++)
            {
                float a=Random.value*Mathf.PI*2f;var side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Random.Range(.6f,2.4f);
                Emit(center,(side+Vector3.up*Random.Range(3.2f,5.6f))*power*.75f,palette[i%palette.Length],Random.Range(.028f,.05f)*Mathf.Max(3f,extent),Random.Range(1.4f,2.3f),1.1f,9f,0,flat);
            }
        }
        // One round cloud that rises and swells.
        public void Smoke(Vector3 at,Vector3 velocity,Material material,float size,float life)=>
            Emit(at,velocity,material,size,life,1.2f,-1.1f,1.3f,Vector3.one);

        public void Emit(Vector3 position,Vector3 velocity,Material material,float size,float life,float drag,float fall,float grow,Vector3 shape)
        {
            if(!ready)return;
            ref var c=ref chips[next];next=(next+1)%chips.Length;
            c.view.position=position;c.view.rotation=Random.rotation;c.view.localScale=Vector3.zero;c.shape=shape;c.fall=fall;c.grow=grow;
            c.velocity=velocity;c.spin=Random.insideUnitSphere*(fall>0?540f:50f);c.life=life;c.age=0;c.size=size;c.drag=drag;
            c.renderer.sharedMaterial=material;c.renderer.enabled=true;
        }
        void Update()
        {
            if(!ready)return;float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            for(int i=0;i<chips.Length;i++)
            {
                ref var c=ref chips[i];if(!c.renderer.enabled)continue;
                c.age+=dt;if(c.age>=c.life){c.renderer.enabled=false;continue;}
                c.velocity+=Vector3.down*c.fall*dt;c.velocity*=Mathf.Exp(-c.drag*dt);
                c.view.position+=c.velocity*dt;c.view.Rotate(c.spin*dt,Space.World);
                float k=c.age/c.life;c.view.localScale=c.shape*(c.size*(1f+c.grow*k)*Mathf.Min(1f,Mathf.Min(k*12f,(1f-k)*3f)));
            }
        }
        public void Cancel(){if(ready)for(int i=0;i<chips.Length;i++)chips[i].renderer.enabled=false;}
        void OnDisable()=>Cancel();
    }
}
