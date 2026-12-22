// The floor under a model shows only shadows: a blurred contact shadow baked
// from the footprint and the key light's soft shadow, fading out with distance.
Shader "Brickora/Ground"
{
    Properties { _MainTex ("Contact", 2D) = "black" {} _Color ("Shadow tint", Color) = (0.1,0.15,0.25,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            sampler2D _MainTex; fixed4 _Color;
            #if defined(SHADOWS_SCREEN) && defined(UNITY_NO_SCREENSPACE_SHADOWS) && defined(SHADOWS_NATIVE)
                #define TOY_SOFT_SHADOW
                float4 _ShadowMapTexture_TexelSize;
            #endif
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; SHADOW_COORDS(1) };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; TRANSFER_SHADOW(o) return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                #ifdef TOY_SOFT_SHADOW
                    float3 c = i._ShadowCoord.xyz; float2 t = _ShadowMapTexture_TexelSize.xy * 2.2; half s = 0;
                    [unroll] for (int k = 0; k < 8; k++)
                    {
                        float a = k * .785398 + .4; float r = k % 2 ? 1.0 : 2.1;
                        s += UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + t * r * float2(cos(a), sin(a)), c.z));
                    }
                    s *= .125;
                #else
                    half s = SHADOW_ATTENUATION(i);
                #endif
                float2 q = i.uv * 2 - 1; half fade = 1 - smoothstep(.55, 1, length(q));
                half contact = tex2D(_MainTex, i.uv).r;
                half dark = 1 - (1 - contact * .62) * (1 - (1 - s) * .34);
                return fixed4(_Color.rgb, dark * fade);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback Off
}
