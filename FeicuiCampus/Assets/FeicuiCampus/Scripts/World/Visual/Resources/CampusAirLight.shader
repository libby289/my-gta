Shader "Hidden/FeicuiCampus/Sunlit air"
{
    Properties
    {
        _CampusAirResponse ("Air response", Float) = 0.86
        _CampusWetness ("Pavement wetness", Range(0, 1)) = 0.72
        _CampusReflection ("Pavement reflection", Float) = 0.92
        _CampusWetDistanceFade ("Pavement distance fade", Float) = 0.92
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _CampusAirResponse;
            float _CampusWetness;
            float _CampusReflection;
            float _CampusWetDistanceFade;

            float4 Fullscreen(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

        ENDHLSL

        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Fullscreen
            #pragma fragment Scatter
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Scatter(float4 pixel : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(pixel);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 origin = GetCameraPositionWS();
                float3 ray = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP) - origin;
                float travel = max(length(ray), .01);
                float3 dir = ray / travel;
                Light key = GetMainLight();
                float focus = saturate(dot(key.direction, dir));
                float grazing = saturate(1 - 1.9 * key.direction.y);
                float distanceInAir = min(travel, 86.0);
                // Stratify the ray within a pixel. The jitter is screen-stable and filtered by TAA.
                float jitter = frac(52.982 * frac(dot(pixel.xy, float2(.06711056, .00583715))));
                const int count = 10;
                float3 stepWS = dir * distanceInAir / count;
                float3 sampleWS = origin + stepWS * jitter;
                half lit = 0;
                UNITY_LOOP for (int i = 0; i < count; ++i)
                {
                    // Use a single comparison per step, not the surface soft-shadow kernel.
                    lit += MainLightRealtimeShadow(TransformWorldToShadowCoord(sampleWS));
                    sampleWS += stepWS;
                }
                lit *= 1.0h / count;
                float height = max(0, origin.y + .46 * distanceInAir * dir.y - 3);
                float density = distanceInAir * lerp(.00042, .00105, grazing) * exp2(-.095 * height);
                float forward = .10 + pow(focus, 5.0) * .72 + pow(focus, 20.0) * 1.05;
                half3 inScatter = unity_FogColor.rgb * .14h + key.color * (lit * forward * .46h);
                density *= _CampusAirResponse;
                return half4(inScatter * density, density);
            }
            ENDHLSL
        }
        Pass
        {
            Name "AfterRain"
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Fullscreen
            #pragma fragment Paving
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float Hash(float2 p)
            {
                float3 a = frac(p.xyx * float3(.1031, .1030, .0973));
                a += dot(a, a.yzx + 33.33);
                return frac((a.x + a.y) * a.z);
            }

            float Patches(float2 p)
            {
                float2 cell = floor(p);
                float2 xy = frac(p);
                xy = xy * xy * (3.0 - 2.0 * xy);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), xy.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), xy.x), xy.y);
            }

            // Local screen-space rays. March in metres, then refine the depth crossing;
            // sky and disoccluded samples fade back into the existing surface lighting.
            half4 Paving(float4 pixel : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(pixel);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 pos = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 eye = GetCameraPositionWS();
                float3 ray = pos - eye;
                float distanceWS = max(length(ray), .001);
                ray /= distanceWS;
                // Road ribbons are at 24-64 mm and the west concrete at 81 mm. Exclude
                // the meadow (0), lake (-580 mm), sloped banks, rooftops and façades.
                float3 plane = cross(ddx(pos), ddy(pos));
                float flatness = abs(plane.y) * rsqrt(max(1e-16, dot(plane, plane)));
                if (pos.y < .014 || pos.y > .096 || flatness < .986 || distanceWS > 39 || ray.y >= -.029)
                    return 0;
                float2 p = pos.xz * float2(.58, .72);
                float ripples = Patches(18 * p);
                float patches = Patches(p) * .62 + Patches(p * 3.7) * .26 + ripples * .12;
                float distanceFade = 1 - smoothstep(21, 39, distanceWS * _CampusWetDistanceFade);
                float wet = smoothstep(.40, .68, patches) * distanceFade * _CampusWetness;
                if (wet < .025) return 0;
                ray.y = -ray.y;
                float3 start = pos + float3(0, .019, 0);
                float3 finish = start + ray * 36;
                float endDepth = -TransformWorldToView(finish).z;
                if (endDepth < .1) return 0;
                float2 endUV = ComputeNormalizedDeviceCoordinates(finish, UNITY_MATRIX_VP);
                float startDepth = -TransformWorldToView(start).z;
                float2 startUV = ComputeNormalizedDeviceCoordinates(start, UNITY_MATRIX_VP);
                float2 deltaUV = endUV - startUV;
                float2 at = startUV;
                float prev = 0;
                float hit = 0;
                float grain = frac(52.982 * frac(dot(pixel.xy, float2(.06711056, .00583715))));
                UNITY_LOOP for (int i = 0; i < 16; ++i)
                {
                    float u = (i + .57 + grain * .39) * (1.0 / 16);
                    at = startUV + deltaUV * u;
                    if (any(at < .002) || any(at > .998)) break;
                    float scene = LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams);
                    float z = rcp(lerp(rcp(startDepth), rcp(endDepth), u));
                    if (z > scene && scene > startDepth - .04)
                    {
                        float lo = prev, hi = u;
                        UNITY_UNROLL for (int j = 0; j < 3; ++j)
                        {
                            float mid = (lo + hi) * .5;
                            float actual = LinearEyeDepth(SampleSceneDepth(startUV + deltaUV * mid), _ZBufferParams);
                            if (rcp(lerp(rcp(startDepth), rcp(endDepth), mid)) > actual) hi = mid;
                            else lo = mid;
                        }
                        at = startUV + deltaUV * hi;
                        float travel = rcp(lerp(rcp(startDepth), rcp(endDepth), hi));
                        float gap = travel - LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams);
                        hit = 1 - smoothstep(.11, .43 + .012 * travel, abs(gap));
                        break;
                    }
                    prev = u;
                }
                float2 edge = min(at, 1.0 - at);
                float visible = smoothstep(.005, .105, min(edge.x, edge.y));
                // Soft sky tint for misses; no hard screen border or distant off-screen ghosts.
                float fresnel = pow(saturate(1 - ray.y), 4.0);
                float a = wet * (.10 + .27 * fresnel);
                float2 rough = (ripples - .5) * float2(.0015, .0035);
                half3 reflected = SampleSceneColor(saturate(at + rough));
                half3 sky = unity_FogColor.rgb * (.24h + .34h * fresnel);
                half3 radiance = lerp(sky, min(reflected * _CampusReflection, 2.25h), hit * visible);
                return half4(radiance * a, a + .055h * wet);
            }
            ENDHLSL
        }
    }
}
