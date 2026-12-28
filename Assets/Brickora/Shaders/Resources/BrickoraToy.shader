// Moulded toy plastic, lit in one pass: a warm soft key with a shadow, a cool
// fill, sky and ground bounce, a studio reflection and a thin rim. Contact
// shading (around studs, at seams and corners) comes from the part layout in
// UV0, so hundreds of bricks need no textures and no screen effects.
// Special finishes: _Metal tints the gloss and the studio with the colour
// (gold), _Sparkle adds tiny flakes that glint as the view turns (glitter),
// _Clear lets the scene show through while the edges and glints stay
// (clear, drawn after the opaque parts without writing depth).
Shader "Brickora/Toy"
{
    Properties
    {
        _Color ("Plastic", Color) = (1,1,1,1)
        _Glossiness ("Gloss", Range(0,1)) = 0.72
        _Glow ("Glow", Color) = (0,0,0,0)
        _Metal ("Metal", Range(0,1)) = 0
        _Sparkle ("Sparkle", Range(0,1)) = 0
        _Clear ("Clear", Range(0,1)) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "AutoLight.cginc"
    float _ToySpin;
    // Wheels turn around their own axle; spin = (axle height, 1).
    void Spin(inout float3 p, inout float3 n, float2 spin)
    {
        float s, c; sincos(_ToySpin * spin.y, s, c);
        float2 q = float2(p.y - spin.x * spin.y, p.z);
        p.yz = float2(q.x * c - q.y * s + spin.x * spin.y, q.x * s + q.y * c);
        n.yz = float2(n.y * c - n.z * s, n.y * s + n.z * c);
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            half4 _Color, _Glow; half _Glossiness, _Metal, _Sparkle, _Clear;
            half3 _ToySky, _ToyBounce, _ToyKey;
            samplerCUBE _ToyStudio;
            #if defined(SHADOWS_SCREEN) && defined(UNITY_NO_SCREENSPACE_SHADOWS) && defined(SHADOWS_NATIVE)
                #define TOY_SOFT_SHADOW
                float4 _ShadowMapTexture_TexelSize;
            #endif

            struct appdata
            {
                float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR;
                float4 layout : TEXCOORD0; float2 spin : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION; fixed4 color : COLOR;
                float3 normal : TEXCOORD0; float3 world : TEXCOORD1; float3 local : TEXCOORD2; float4 layout : TEXCOORD3; half3 localNormal : TEXCOORD4;
                SHADOW_COORDS(5)
            };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v);
                o.local = v.vertex.xyz; o.localNormal = v.normal;
                Spin(v.vertex.xyz, v.normal, v.spin);
                o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color;
                o.normal = UnityObjectToWorldNormal(v.normal); o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.layout = v.layout;
                TRANSFER_SHADOW(o)
                return o;
            }
            half Shadow(v2f i)
            {
                #ifdef TOY_SOFT_SHADOW
                    // Five filtered taps on a small ring: soft on phones too.
                    float3 c = i._ShadowCoord.xyz; float2 t = _ShadowMapTexture_TexelSize.xy;
                    half s = UNITY_SAMPLE_SHADOW(_ShadowMapTexture, c);
                    s += UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + t * float2(1.6, .7), c.z));
                    s += UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + t * float2(-.7, 1.6), c.z));
                    s += UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + t * float2(-1.6, -.7), c.z));
                    s += UNITY_SAMPLE_SHADOW(_ShadowMapTexture, float3(c.xy + t * float2(.7, -1.6), c.z));
                    return s * .2;
                #else
                    return SHADOW_ATTENUATION(i);
                #endif
            }
            // Where two bricks meet or a stud stands, less light gets in.
            half Contact(float3 p, half3 n, float4 layout)
            {
                half known = step(.001, layout.z);
                half ao = lerp(.58, 1, smoothstep(0, .09, p.y));
                float2 edge = layout.xy - .013 - abs(p.xz);
                ao *= lerp(.74, 1, smoothstep(.002, .035, max(edge.x, edge.y)));
                float2 cell = frac(p.xz + layout.xy) - .5; half ring = length(cell);
                half stud = layout.w < .5 ? 0 : layout.w < 1.5 ? 1 : step(layout.y - 1, p.z);
                half top = saturate(n.y) * step(abs(p.y - layout.z), .012);
                ao *= 1 - .42 * stud * top * (1 - smoothstep(.27, .43, ring));
                half above = step(layout.z + .004, p.y);
                ao *= 1 - .32 * above * (1 - smoothstep(0, .07, p.y - layout.z));
                return lerp(1, ao, known);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 view = unity_OrthoParams.w > .5 ? half3(UNITY_MATRIX_V[2].xyz) : normalize(_WorldSpaceCameraPos - i.world);
                half3 sun = _WorldSpaceLightPos0.xyz;
                half3 albedo = GammaToLinearSpace(lerp(i.color.rgb, _Color.rgb, i.color.a));
                half ao = Contact(i.local, i.localNormal, i.layout), shadow = Shadow(i);
                half key = saturate((dot(n, sun) + .12) / 1.12) * shadow;
                half up = n.y * .5 + .5;
                half3 light = _ToyKey * key + lerp(_ToyBounce, _ToySky, up) * ao;
                light += half3(.13, .16, .21) * saturate(dot(n, half3(.80, .40, -.45))) * ao;
                // Metal takes less light into its body and gives it back as coloured gloss.
                half3 body = albedo * light * (1 - .45 * _Metal);

                // Gloss: a tight lamp glint, its broad halo and the studio around.
                half3 h = normalize(sun + view); half nh = saturate(dot(n, h)), nv = saturate(dot(n, view));
                half edge = 1 - nv; half fresnel = .04 + .34 * edge * edge * edge * edge * edge;
                half lit = lerp(.25, 1, shadow) * ao;
                half3 tint = lerp(half3(1, 1, 1), albedo * 2.4 + .04, _Metal);
                half3 shine = _ToyKey * tint * (pow(nh, 140) * .55 + pow(nh, 26) * (.055 + .45 * _Metal)) * lit * _Glossiness;
                half3 studio = texCUBElod(_ToyStudio, half4(reflect(-view, n), lerp(4, .8, _Glossiness))).rgb;
                shine += studio * studio * tint * lerp(fresnel, .5 + fresnel, _Metal) * 1.5 * _Glossiness * lerp(.4, 1, ao);
                // Metal mirrors the sky above and the ground below in its own colour, with a broad sheen.
                if (_Metal > 0)
                {
                    half3 mirror = reflect(-view, n);
                    shine += tint * lerp(_ToyBounce, _ToySky, saturate(mirror.y * .5 + .5)) * .5 * _Metal * ao;
                    shine += _ToyKey * tint * pow(nh, 8) * .32 * _Metal * lit;
                }
                shine += (albedo * .7 + .06) * edge * edge * edge * up * .26 * ao;
                shine += _Glow.rgb * _Glow.a * (.16 + .84 * edge * edge);

                // Glitter: about half of the tiny cells hold a flake turned its own way.
                if (_Sparkle > 0)
                {
                    float3 cell = floor(i.local * 15);
                    float3 r = frac(sin(float3(dot(cell, float3(127.1, 311.7, 74.7)), dot(cell, float3(269.5, 183.3, 246.1)), dot(cell, float3(113.5, 271.9, 124.6)))) * 43758.5453);
                    half3 flake = normalize(n + (half3(r) - .5) * 1.7);
                    half glint = pow(saturate(dot(flake, h)), 40) * step(.5, r.x) * (.65 + .35 * sin(_Time.y * 2.6 + r.y * 40));
                    half3 room = texCUBElod(_ToyStudio, half4(reflect(-view, flake), 2)).rgb;
                    shine += (_ToyKey * glint * 2.4 * lit + room * room * step(.82, r.z) * .5 * ao) * _Sparkle * (albedo * .6 + .55);
                }

                // Clear: the body lets the scene through; edges and glints stay.
                half alpha = lerp(1, saturate(.22 + .55 * edge * edge), _Clear);
                half3 c = body * alpha + shine * lerp(1, 1.25, _Clear);

                // Soft shoulder: white keeps its shape, colours keep their hue.
                half peak = max(c.r, max(c.g, c.b)); half over = max(0, peak - .72);
                c *= peak > .72 ? (.72 + .28 * (1 - exp(-over / .28))) / peak : 1;
                return fixed4(LinearToGammaSpace(c), alpha);
            }
            ENDCG
        }
        Pass
        {
            Name "SHADOW"
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_shadowcaster
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 spin : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); Spin(v.vertex.xyz, v.normal, v.spin);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback Off
}
