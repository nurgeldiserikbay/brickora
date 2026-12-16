using UnityEngine;

namespace Brickora
{
    // One reusable pulse per build view. Caller owns the supplied transparent
    // material and invokes Trigger only after a successful placement.
    public sealed class ContactPulse : MonoBehaviour
    {
        Mesh mesh;
        MeshRenderer visual;
        Transform ring;
        float elapsed;
        float radius;
        const float Duration=.24f;

        public void Initialize(Material material,int layer)
        {
            if(visual!=null)return;
            if(material==null)throw new System.ArgumentNullException(nameof(material));
            var child=new GameObject("Contact pulse");
            child.layer=layer;
            ring=child.transform;
            ring.SetParent(transform,false);
            mesh=new Mesh{name="Contact ring"};
            const int segments=48;
            var vertices=new Vector3[(segments+1)*2];
            var normals=new Vector3[vertices.Length];
            var triangles=new int[segments*6];
            for(int i=0;i<=segments;i++)
            {
                float a=i*Mathf.PI*2/segments;
                var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                vertices[i*2]=direction*.92f;
                vertices[i*2+1]=direction;
                normals[i*2]=normals[i*2+1]=Vector3.up;
                if(i==segments)continue;
                int v=i*2,t=i*6;
                triangles[t]=v;triangles[t+1]=v+2;triangles[t+2]=v+1;
                triangles[t+3]=v+1;triangles[t+4]=v+2;triangles[t+5]=v+3;
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.triangles=triangles;mesh.RecalculateBounds();
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            visual=child.AddComponent<MeshRenderer>();
            visual.sharedMaterial=material;
            visual.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            visual.receiveShadows=false;
            visual.enabled=false;
        }

        public void Trigger(Vector3 worldPosition,float footprintRadius,bool reducedMotion)
        {
            if(visual==null)return;
            Cancel();
            if(reducedMotion)return;
            ring.position=worldPosition+Vector3.up*.025f;
            radius=Mathf.Max(.15f,footprintRadius);
            elapsed=0;
            ring.localScale=Vector3.one*radius*.85f;
            visual.enabled=true;
        }
        public void Cancel(){if(visual!=null)visual.enabled=false;}
        void Update()
        {
            if(visual==null||!visual.enabled)return;
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/Duration);
            ring.localScale=Vector3.one*radius*Mathf.Lerp(.85f,1.28f,1-(1-t)*(1-t));
            if(t>=1)Cancel();
        }
        void OnDisable()=>Cancel();
        void OnDestroy()
        {
            if(ring!=null)Destroy(ring.gameObject);
            if(mesh!=null)Destroy(mesh);
        }
    }
}
