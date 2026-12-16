Shader "Brickora/Contact"
{
    Properties
    {
        _Color ("Tint", Color) = (0.2,0.85,0.72,0.65)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 position : SV_POSITION; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return _Color*i.color; }
            ENDCG
        }
    }
    Fallback Off
}
