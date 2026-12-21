Shader "FeicuiCampus/RocketFX"
{
    Properties
    {
        [NoScaleOffset] _Turbulence ("Billow height and gradient", 2D) = "gray" {}
        [NoScaleOffset] _SmokeAtlas ("Smoke sprite mask (alpha)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "ThermalPlume"
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Premultiplied smoke and emissive (alpha zero) sparks coexist in one ordered draw.
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Turbulence);
            SAMPLER(sampler_Turbulence);
            TEXTURE2D(_SmokeAtlas);
            SAMPLER(sampler_SmokeAtlas);

            struct Attributes
            {
                float3 centre : POSITION;
                half4 tint : COLOR;
                float4 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 tint : TEXCOORD1;
                float4 flow : TEXCOORD2; // moving field coordinates, view depth, fog
                half3 key : TEXCOORD3;
                float2 sprite : TEXCOORD4; // rotated sprite corner uv for the smoke mask
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 centre = TransformObjectToWorld(v.centre);
                float3 view = TransformWorldToView(centre);
                float shape = v.uv.z;
                o.uv = v.uv;
                o.tint = v.tint;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.tint.rgb = SRGBToLinear(o.tint.rgb);
                #endif
                o.flow.xy = v.uv.xy;
                o.sprite = 0.5;
                if (shape < 2.5) // smoke, fire, glare
                {
                    view.xy += v.uv.xy * v.data.w;
                    float seed = v.data.x;
                    float s, c;
                    sincos(seed * 6.283185 + v.uv.w * (frac(seed * 5.33) - 0.5) * 2.2, s, c);
                    float2 rotated = mul(float2x2(c, -s, s, c), v.uv.xy);
                    o.flow.xy = rotated * 0.36 + seed * float2(3.7, 1.3);
                    o.sprite = rotated * 0.5 + 0.5;
                }
                else if (shape > 3.5) // sparks, jet and wake. Ring corners are already in the hit plane.
                {
                    float3 axis = v.data.xyz;
                    float3 side = cross(axis, GetWorldSpaceViewDir(centre));
                    float3 offset = side * rsqrt(max(dot(side, side), 1e-10)) * (v.data.w * v.uv.x);
                    view += TransformWorldToViewDir(offset);
                }
                o.positionCS = TransformWViewToHClip(view);
                o.flow.z = -view.z;
                o.flow.w = ComputeFogFactor(o.positionCS.z);
                o.key = SafeNormalize(TransformWorldToViewDir(_MainLightPosition.xyz) + half3(-0.26, 0.66, 0.34));
                return o;
            }

            half3 Field(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Turbulence, sampler_Turbulence, uv).rgb;
            }

            half ContactFade(Varyings i, half softness)
            {
                if (_CameraDepthTexture_TexelSize.z < 2.0) return 1.0h;
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float depth = unity_OrthoParams.w == 0 ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                return saturate((depth - i.flow.z) * softness);
            }

            half4 Billow(Varyings i)
            {
                float2 p = i.uv.xy;
                float age = i.uv.w;
                half rr = dot(p, p);
                half3 field = Field(i.flow.xy - float2(0.06, 0.21) * age);
                half3 eddy = Field(i.flow.yx * 1.87 + field.gb * 0.12 + float2(0.24, -0.11) * age);
                half noise = field.r * 0.67h + eddy.r * 0.33h - 0.5h;
                half height = 1.0h - rr + noise * 1.48h;
                half density = smoothstep(0.04h, 0.94h, height) * (1.0h - smoothstep(0.58h, 1.0h, rr));
                half alpha = density * i.tint.a * ContactFade(i, 3.6h);
                // Blend in the sprite silhouette so puffs get a photographic cloud edge instead
                // of relying on the procedural field alone. White default = no change.
                half mask = SAMPLE_TEXTURE2D(_SmokeAtlas, sampler_SmokeAtlas, i.sprite).a;
                alpha *= lerp(1.0h, smoothstep(0.03h, 0.62h, mask), 0.62h);
                if (i.uv.z < 0.5) // ash and lifted dust, gently lit from the scene sun
                {
                    half2 slope = field.gb + 0.45h * eddy.bg - 0.725h;
                    half3 n = SafeNormalize(half3(p - slope * 1.5h, sqrt(saturate(height))));
                    half wrap = saturate(0.48h + 0.52h * dot(n, i.key));
                    half edge = saturate(1.0h - height) * wrap;
                    half sun = saturate(dot(_MainLightColor.rgb, half3(0.23h, 0.62h, 0.15h)));
                    half3 ash = i.tint.rgb * (0.56h + wrap * 0.96h + noise * 0.95h);
                    ash += half3(0.17h, 0.155h, 0.14h) * edge;
                    ash *= lerp(half3(0.39h, 0.46h, 0.57h), half3(1, 1, 1), sun);
                    return half4(ash * alpha, alpha);
                }

                // A self-occluding soot skin cools before the bright fissures between lobes.
                half heat = saturate(0.51h + 0.76h * height + noise * 0.88h - age * 1.37h);
                half3 flame = lerp(half3(0.035h, 0.016h, 0.012h), i.tint.rgb * 2.9h, smoothstep(0.07h, 0.54h, heat));
                flame += half3(1.6h, 0.91h, 0.12h) * smoothstep(0.46h, 0.86h, heat);
                flame += half3(1.45h, 1.68h, 1.28h) * smoothstep(0.81h, 1.0h, heat);
                return half4(flame * alpha, alpha * (0.9h - 0.32h * heat));
            }

            half4 Thermal(Varyings i)
            {
                float2 p = i.uv.xy;
                float shape = i.uv.z, age = i.uv.w;
                half3 tint = i.tint.rgb;
                half a = i.tint.a;
                if (shape < 1.5) return Billow(i);
                if (shape < 2.5) // compact hot disc with a broad, low-energy halo
                {
                    half r2 = dot(p, p);
                    half halo = exp2(-6.4h * r2) * saturate(1.0h - r2);
                    half centre = exp2(-56.0h * r2);
                    return half4((tint * halo * 1.65h + half3(3.7h, 3.2h, 2.2h) * centre) * a, 0);
                }
                if (shape < 3.5) // uneven leading pressure wave and weaker trough behind it
                {
                    float n = Field(p * 0.83 + 0.09 * age).r;
                    float r = length(p) + (n - 0.5) * 0.08;
                    float w = clamp(fwidth(r), 0.009 + 0.027 * age, 0.07);
                    half crest = 1.0 - smoothstep(w, 2.4 * w, abs(r - 0.89));
                    half echo = exp2(-220.0 * (r - 0.77) * (r - 0.77));
                    half strength = (crest + echo * 0.33h) * (0.18h + n) * saturate((1.0 - r) * 10.0);
                    return half4(tint * a * strength, 0);
                }
                half across = saturate(1.0 - p.x * p.x);
                if (shape < 4.5) // a taper, not a line with square caps
                {
                    half tip = saturate(1.0 - abs(p.y - 0.74) * 1.34) * saturate((1.0 - p.y) * 5.0);
                    return half4((tint * 3.4h + 0.32h) * (across * across * tip * a), 0);
                }
                if (shape < 5.5) // nozzle to exhaust: travelling cells inside a broken orange sheath
                {
                    half n = Field(float2(0.23 * p.x, p.y * 0.82 - age * 4.3)).r;
                    half core = exp2(-11.0 * p.x * p.x);
                    half cells = 0.74h + 0.26h * cos(26.0 * p.y - 35.0 * age);
                    half3 light = tint * (n + 0.3h) * 2.45h + half3(3.9h, 2.9h, 1.65h) * core * cells;
                    half falloff = saturate((1.0 - p.y) * 1.5 + (n - 0.5h) * 0.55h);
                    return half4(light * (a * across * across * falloff * saturate((1.0 - p.y) * 8.0)), 0);
                }
                // Longitudinal coordinate is attached to the flight path, not the moving nozzle.
                half grain = Field(float2(0.23 * p.x + age * 0.08, p.y)).r;
                half alpha = a * across * across * saturate(1.43h * grain + 0.1h) * ContactFade(i, 6.0h);
                return half4(tint * (0.55h + grain * 0.96h) * alpha, alpha);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 layer = Thermal(i);
                layer.rgb = MixFogColor(float3(layer.rgb), float3(unity_FogColor.rgb) * layer.a, i.flow.w);
                // Keep a close launch from filling the first-person camera with a clipped quad.
                return layer * smoothstep(0.12, 0.84, i.flow.z);
            }
            ENDHLSL
        }
    }
}
