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
        MaterialPropertyBlock properties;
        int colorProperty;
        Color initialColor;
        float elapsed;
        float radius;
        const float Duration=.24f;

        // Built-in pipeline only. Caller owns the returned shared material.
        // A missing shader disables optional effects rather than blocking play.
        public static Material CreateMaterial()
        {
            if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)return null;
            var shader=Resources.Load<Shader>("BrickoraContact");
            if(shader==null||!shader.isSupported)return null;
            return new Material(shader){name="Brickora contact effect"};
        }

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
            // Feather the ring edges using vertex alpha, with no texture or extra pass.
            const int bands=3;
            var vertices=new Vector3[segments*bands];
            var colors=new Color32[vertices.Length];
            var triangles=new int[segments*(bands-1)*6];
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments;
                var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int v=i*bands,next=((i+1)%segments)*bands;
                vertices[v]=direction*.92f;
                vertices[v+1]=direction*.96f;
                vertices[v+2]=direction;
                colors[v]=colors[v+2]=new Color32(255,255,255,0);
                colors[v+1]=new Color32(255,255,255,255);
                for(int band=0;band<bands-1;band++)
                {
                    int t=(i*(bands-1)+band)*6,p=v+band,q=next+band;
                    triangles[t]=p;triangles[t+1]=q;triangles[t+2]=p+1;
                    triangles[t+3]=p+1;triangles[t+4]=q;triangles[t+5]=q+1;
                }
            }
            mesh.vertices=vertices;mesh.colors32=colors;mesh.triangles=triangles;mesh.RecalculateBounds();
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            visual=child.AddComponent<MeshRenderer>();
            visual.sharedMaterial=material;
            colorProperty=material.HasProperty("_BaseColor")?Shader.PropertyToID("_BaseColor"):
                material.HasProperty("_Color")?Shader.PropertyToID("_Color"):-1;
            if(colorProperty!=-1){properties=new MaterialPropertyBlock();initialColor=material.GetColor(colorProperty);}
            visual.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            visual.receiveShadows=false;
            visual.enabled=false;
        }

        public void Trigger(Vector3 worldPosition,float footprintRadius,bool reducedMotion)
        {
            if(visual==null)return;
            Cancel();
            if(reducedMotion||!isActiveAndEnabled)return;
            ring.position=worldPosition+Vector3.up*.025f;
            radius=Mathf.Max(.15f,footprintRadius);
            elapsed=0;
            ring.localScale=Vector3.one*radius*.85f;
            SetOpacity(1f);
            visual.enabled=true;
        }
        void SetOpacity(float amount)
        {
            if(properties==null)return;
            Color color=initialColor;
            color.a*=amount;
            properties.SetColor(colorProperty,color);
            visual.SetPropertyBlock(properties);
        }
        public void Cancel(){if(visual!=null)visual.enabled=false;}
        void Update()
        {
            if(visual==null||!visual.enabled)return;
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/Duration);
            ring.localScale=Vector3.one*radius*Mathf.Lerp(.85f,1.28f,1-(1-t)*(1-t));
            SetOpacity((1-t)*(1-t));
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
