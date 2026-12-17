Shader "FeicuiCampus/LakeWater"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.035,0.22,0.26,1)
        _ShallowColor ("Shore Water", Color) = (0.15,0.30,0.21,1)
        _ReflectedSky ("Reflected Sky", Color) = (0.44,0.65,0.73,1)
        _SunTint ("Sun Glints", Color) = (1,0.79,0.46,1)
        [HideInInspector] _LakeReflectionTexture ("Reflected lake scene", 2D) = "black" {}
        [HideInInspector] _LakeReflectionAmount ("Reflection availability", Float) = 0
        [HideInInspector] _LakeRippleCount ("Ripple count", Float) = 0
        [HideInInspector] _LakeSpray ("Spray mode", Float) = 0
        [HideInInspector] _LakeSrcBlend ("Source blend", Float) = 1
        [HideInInspector] _LakeDstBlend ("Destination blend", Float) = 0
        [HideInInspector] _LakeZWrite ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15" }
        Pass
        {
            Name "Lake"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            Blend [_LakeSrcBlend] [_LakeDstBlend]
            ZWrite [_LakeZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Matches CampusWater.RippleCapacity. Bounds skip the loop across undisturbed water.
            #define LAKE_RIPPLE_CAPACITY 32
            TEXTURE2D(_LakeReflectionTexture);
            SAMPLER(sampler_LakeReflectionTexture);
            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _ReflectedSky;
                half4 _SunTint;
                float _LakeRippleCount;
                float _LakeReflectionAmount;
                float4x4 _LakeReflectionMatrix;
                float _LakeSpray;
                float4 _LakeRippleBounds;
                float4 _LakeRippleOriginAge[LAKE_RIPPLE_CAPACITY];
                float4 _LakeRippleHeading[LAKE_RIPPLE_CAPACITY];
            CBUFFER_END

            struct MeshInput
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 tint : COLOR;
            };

            Varyings vert(MeshInput v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }

            float SoftCrest(float offset, float width, float footprint)
            {
                // Wider, fainter crests at a grazing view prevent thin lines from flickering.
                float span = width + footprint;
                return (1 - smoothstep(0, span, abs(offset))) * (width / span);
            }

            // x is the lit crest, y is the adjacent darker trough.
            float2 Disturbance(float2 position, float footprint)
            {
                float2 splashAndWake = 0;
                int count = min((int)_LakeRippleCount, LAKE_RIPPLE_CAPACITY);
                if (count == 0 || any(position < _LakeRippleBounds.xy) || any(position > _LakeRippleBounds.zw))
                    return splashAndWake;

                [loop] for (int index = 0; index < count; ++index)
                {
                    float4 eventData = _LakeRippleOriginAge[index];
                    float4 heading = _LakeRippleHeading[index];
                    float2 offset = position - eventData.xy;
                    float distanceSquared = dot(offset, offset);
                    if (distanceSquared > heading.w) continue;

                    float age = eventData.z;
                    float fade = smoothstep(0, .09, age) * (1 - smoothstep(.21, 1, age)) * eventData.w;
                    float aft = -dot(offset, heading.xy);
                    float side = abs(dot(offset, float2(-heading.y, heading.x)));
                    if (heading.z < .5)
                    {
                        float radius = .19 + age * lerp(2.25, 3.65, eventData.w);
                        float front = sqrt(distanceSquared) - radius;
                        float primary = SoftCrest(front, .13 + age * .055, footprint);
                        float secondary = SoftCrest(front + .16 + age * .47, .105, footprint);
                        float trough = SoftCrest(front + .17, .21, footprint);
                        splashAndWake += float2(primary + secondary * .52, trough) * fade;
                    }
                    else
                    {
                        float scale = heading.z > 1.5 ? .72 : 1;
                        float tail = aft / scale - age * 1.18;
                        if (tail < -.15 || tail > 2.95) continue;

                        float envelope = smoothstep(-.15, .34, tail) * (1 - smoothstep(1.38, 2.95, tail));
                        float edge = side / scale - (.10 + tail * .34 + tail * tail * .032 + age * .42);
                        float crest = SoftCrest(edge, .14, footprint / scale);
                        float inner = SoftCrest(edge + .30, .12, footprint / scale);
                        float trough = SoftCrest(edge + .14, .25, footprint / scale);
                        splashAndWake += float2(crest + inner * age * .52, trough) * (envelope * fade);
                    }
                }
                return saturate(splashAndWake);
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light key = GetMainLight();
                if (_LakeSpray > .5)
                {
                    float2 uv = i.uv * 2 - 1;
                    half softness = 1 - smoothstep(.16, 1, dot(uv, uv));
                    half3 lightTint = lerp(half3(.44, .52, .59), key.color, .46h);
                    return half4(MixFog(i.tint.rgb * lightTint, i.fog), i.tint.a * softness);
                }

                float2 q = i.positionWS.xz;
                float clock = _Time.y;
                float footprint = max(length(ddx(q)), length(ddy(q)));
                float fine = 1 - smoothstep(.13, .78, footprint);
                float medium = 1 - smoothstep(.4, 1.9, footprint);
                float broad = 1 - smoothstep(1.15, 3.9, footprint);
                const float2 wind = float2(.42, .9075);
                const float2 crosswind = float2(-.88, .475);
                // Wind streaks break into overlapping groups as the breeze crosses the trees.
                float2 flow = q - clock * float2(.23, .38);
                float2 distortion = float2(sin(dot(flow, float2(.29, .13))) + cos(dot(flow, float2(-.19, .52))),
                                           cos(dot(flow, float2(.25, -.16))) + sin(dot(flow, float2(.41, .27))));
                float bend = sin(dot(q, crosswind) * .21 - clock * .29);
                float eddies = sin(q.x * .073 + clock * .13) * 2.8 + cos(q.y * .14 + q.x * .053 - clock * .17) * 2.4;
                bend += eddies + sin(q.x * .47 + q.y * .29 + eddies - clock * .3) * .79;
                float swell = dot(q, wind) * 1.12 - clock * 1.04 + bend * .95 + distortion.x;
                float scatter = dot(q, float2(-.46, 1.63)) - clock * 1.22 + distortion.y + eddies;
                float chop = dot(q, crosswind) * 2.73 - clock * 1.51 + sin(swell * .63) * .70 + 1.54 * distortion.y;
                float capillary = dot(q, float2(.96, .28)) * 7.6 - clock * 2.61 + sin(chop) * .64 + distortion.x;
                float variation = .79 + .21 * sin(eddies + distortion.y * .8);
                float2 slope = (wind * cos(swell) * (.041 * broad) + float2(-.321, .947) * cos(scatter) * (.030 * broad)
                    + crosswind * cos(chop) * (.034 * medium) + float2(.86, .51) * cos(capillary) * (.026 * fine)) * variation;
                float3 normalWS = normalize(float3(-slope.x, 1, -slope.y));
                float3 viewWS = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                float3 halfVector = SafeNormalize(viewWS + key.direction);
                half fresnel = pow(1 - saturate(dot(viewWS, normalWS)), 4.1);
                half sunAlignment = saturate(dot(normalWS, halfVector));
                half glints = pow(sunAlignment, 112) * .88h + pow(sunAlignment, 18) * .11h;

                half shallows = smoothstep(.02, .98, i.uv.x);
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb * (.63h + .33h * saturate(key.color.g)), shallows * .79h);
                half swellColor = (.38 * sin(swell) + .29 * sin(scatter) + .27 * sin(chop) * medium + .11 * sin(capillary) * fine) * broad * variation;
                half crests = smoothstep(.35h, .91h, swellColor);
                half troughs = smoothstep(.14h, .87h, -swellColor);

                float shorePhase = i.uv.x * 18.5 - clock * 1.32 + sin(dot(q, wind) * .42 - clock * .35) * 1.06;
                half shoreLaps = smoothstep(.48, .95, sin(shorePhase)) * smoothstep(.15, .70, i.uv.x) * medium;
                shoreLaps *= .46 + .54 * smoothstep(-.72, .62, bend);

                half3 sky = _ReflectedSky.rgb * (.87h + .22h * fresnel);
                if (_LakeReflectionAmount > 0.001)
                {
                    float4 projected = mul(_LakeReflectionMatrix, float4(i.positionWS, 1));
                    float2 reflectionUV = projected.xy / max(projected.w, .001) * .5 + .5;
                    #if UNITY_UV_STARTS_AT_TOP
                        reflectionUV.y = 1 - reflectionUV.y;
                    #endif
                    reflectionUV += slope * (.049 + .082 * fresnel);
                    float2 edgeDistance = min(reflectionUV, 1 - reflectionUV);
                    half border = saturate(min(edgeDistance.x, edgeDistance.y) * 23);
                    half3 reflected = SAMPLE_TEXTURE2D_LOD(_LakeReflectionTexture, sampler_LakeReflectionTexture,
                        saturate(reflectionUV), lerp(1.35, .55, fresnel)).rgb;
                    sky = lerp(sky, reflected * half3(.88, .96, .99), .84h * _LakeReflectionAmount * border * step(.01, projected.w));
                }
                half3 color = lerp(body * (1 - troughs * .15h), sky, .12h + .68h * fresnel);
                color += sky * (crests * .105h + shoreLaps * .19h) + _SunTint.rgb * key.color * glints;

                if (footprint < 1.5)
                {
                    float2 ripples = Disturbance(q, footprint * .74) * (1 - smoothstep(.69, 1.5, footprint));
                    color *= 1 - ripples.y * .28h;
                    color += ripples.x * lerp(half3(.23, .34, .35), sky, .45h) * (.52h + .48h * saturate(key.color.g));
                }
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
