// Sky and floor in one gradient around the camera, meeting in a hazy horizon.
Shader "Brickora/Sky"
{
    Properties { _Top ("Top", Color) = (0,0,1,1) _Horizon ("Horizon", Color) = (1,1,1,1) _Ground ("Ground", Color) = (0,1,0,1) _Near ("Near ground", Color) = (0,1,0,1) }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" }
        Pass
        {
            ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Top, _Horizon, _Ground, _Near;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float y = normalize(i.dir).y;
                fixed3 sky = lerp(_Horizon.rgb, _Top.rgb, smoothstep(0, .42, y));
                float g = -y; fixed3 ground = lerp(_Horizon.rgb, _Ground.rgb, smoothstep(0, .10, g)); ground = lerp(ground, _Near.rgb, smoothstep(.08, .55, g));
                fixed3 c = y > 0 ? sky : ground;
                // A fine dither hides banding in the long gradients.
                c += (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - .5) / 160;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
