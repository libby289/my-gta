Shader "FeicuiCampus/Festival Bubbles"
{
    Properties
    {
        [HideInInspector] _Shape ("Enamel / Film / Star / Ripple", Float) = 0
        [HideInInspector] _ToyState ("Bounce, refill, phase, blink", Vector) = (0,0,0,0)
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "MilkFrogFestival"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite [_ZWrite]
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ToyState;
                float _Shape;
            CBUFFER_END

            struct InputDataFestival
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            struct Interpolators
            {
                float4 positionCS : SV_POSITION;
                half4 tint : TEXCOORD0;
                float3 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                float3 viewWS : TEXCOORD3;
            };

            Interpolators Vert(InputDataFestival v)
            {
                Interpolators o;
                // Eyelids close around the 142 mm eye line. The grip and lip never move here.
                if (_Shape < 0.5)
                    v.positionOS.y = lerp(v.positionOS.y, 0.142, v.uv.y * _ToyState.w * 0.93);
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.viewWS = GetWorldSpaceViewDir(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.tint = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.tint.rgb = SRGBToLinear(o.tint.rgb);
                #endif
                return o;
            }

            half4 Enamel(Interpolators i)
            {
                float3 n = SafeNormalize(i.normalWS);
                float3 eye = SafeNormalize(i.viewWS);
                float3 key = SafeNormalize(_MainLightPosition.xyz + float3(-0.36, 0.85, -0.2));
                float diffuse = dot(n, key);
                half3 shade = lerp(half3(0.57, 0.65, 0.82), half3(1.02, 1.00, 0.93),
                                   smoothstep(-0.26, 0.24, diffuse));
                shade += smoothstep(0.56, 0.91, diffuse) * 0.13;
                float rim = 1.0 - saturate(dot(n, eye));
                float shine = saturate(dot(n, SafeNormalize(key + eye)));
                half3 colour = i.tint.rgb * shade;
                colour += half3(0.18, 0.33, 0.39) * rim * rim * (0.65 + 0.35 * n.y);
                colour += 0.14 * pow(shine, 16.0) + 0.38 * smoothstep(0.982, 0.998, shine);

                // A soap lens inside the garland and a chase around its individual bulbs.
                if (i.uv.x < 0.0)
                {
                    float sheen = 0.5 + 0.5 * sin(9.0 * rim + n.y * 3.1 + _ToyState.z);
                    half3 film = lerp(half3(0.24, 0.84, 1.0), half3(1.0, 0.51, 0.84), sheen);
                    colour = lerp(colour, film, 0.42) + 0.36 * (_ToyState.x + rim);
                }
                else if (i.uv.x > 0.0)
                {
                    float chase = 0.5 + 0.5 * cos(i.uv.x * 6.283185 - _ToyState.z * 2.0);
                    float lit = 0.28 + 0.26 * chase + _ToyState.x * 1.4 + _ToyState.y * chase;
                    colour += (i.tint.rgb + half3(0.12, 0.18, 0.17)) * lit;
                }
                return half4(colour, 1);
            }

            float Disc(float d, float r, float aa)
            {
                return 1.0 - smoothstep(r - aa, r + aa, d);
            }

            half4 Film(float2 p, float age, half3 tint, float aa)
            {
                float r = length(p);
                float edge = smoothstep(0.60, 0.97, r);
                float band = Disc(abs(r - 0.86), 0.063, aa);
                float wave = 0.5 + 0.5 * sin(8.7 * r - 3.1 * p.x + 2.8 * p.y + 3.4 * age);
                half3 rainbow = lerp(half3(0.35, 0.92, 1.0), half3(1.0, 0.48, 0.79), wave);
                half3 colour = lerp(tint, rainbow, 0.14 + 0.52 * band);
                colour *= 1.0 - 0.38 * smoothstep(0.88, 0.98, r);

                // Two window reflections, a curved shoulder and a warm pool of reflected light.
                float2 q = p - float2(-0.38, 0.45);
                float glint = Disc(length(float2(q.x - q.y, 0.48 * (q.x + q.y))), 0.13, aa);
                glint += Disc(length(p - float2(-0.12, 0.66)), 0.064, aa);
                glint += Disc(abs(r - 0.80), 0.045, aa) * smoothstep(0.65, 1.06, p.y - p.x);
                float bounce = Disc(abs(r - 0.73), 0.052, aa) * smoothstep(0.54, 0.92, -p.y + 0.4 * p.x);
                colour = lerp(colour, half3(1.0, 0.95, 0.63), bounce);
                colour = lerp(colour, half3(1.35, 1.42, 1.4), saturate(glint));
                float opacity = 0.16 + 0.47 * edge + 0.29 * band + glint + 0.49 * bounce;
                return half4(colour, Disc(r, 0.96, aa) * saturate(opacity));
            }

            half4 SugarStar(float2 p, half3 tint, float aa)
            {
                float2 q = abs(p);
                float star = q.x + q.y + 3.6 * q.x * q.y;
                float mask = Disc(star, 0.94, aa * 1.8);
                float centre = Disc(star, 0.47, aa * 1.5);
                float glow = 1.0 - smoothstep(0.12, 0.93, length(p));
                half3 colour = lerp(tint * 1.24, half3(1.58, 1.43, 0.98), centre);
                return half4(colour, saturate(mask + glow * glow * 0.38));
            }

            half4 Ripple(float2 p, float age, half3 tint, float aa)
            {
                float r = length(p);
                float ring = Disc(abs(r - 0.83), lerp(0.105, 0.012, age), aa);
                float dash = Disc(abs(r - 0.64), 0.032, aa) * smoothstep(0.08, 0.17, abs(p.x * p.y));
                half3 colour = lerp(tint * 1.15, half3(1.2, 1.13, 0.82), saturate(p.y * 0.6 + 0.36));
                return half4(colour, saturate(ring + dash * 0.81) * (1.0 - age * age));
            }

            half4 Frag(Interpolators i) : SV_Target
            {
                if (_Shape < 0.5) return Enamel(i);
                // UV and AgePercent are packed into TEXCOORD0.xy/z by the particle renderer.
                float2 p = i.uv.xy * 2.0 - 1.0;
                float age = saturate(i.uv.z);
                float aa = clamp(fwidth(p.x) * 0.65, 0.003, 0.14);
                half4 result;
                if (_Shape < 1.5) result = Film(p, age, i.tint.rgb, aa);
                else if (_Shape < 2.5) result = SugarStar(p, i.tint.rgb, aa);
                else result = Ripple(p, age, i.tint.rgb, aa);
                result.a *= i.tint.a * (1.0 - smoothstep(0.72, 1.0, age));
                return result;
            }
            ENDHLSL
        }
    }
}
