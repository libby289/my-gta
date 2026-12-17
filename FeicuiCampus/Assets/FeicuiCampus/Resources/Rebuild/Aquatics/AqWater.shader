Shader "FeicuiCampus/Aquatics/EastPool"
{
    Properties
    {
        [NoScaleOffset] _Ripple ("Slope RG, focused light B", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }

        Pass
        {
            Name "East pool surface"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Ripple);
            SAMPLER(sampler_Ripple);

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 pool : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS);
                output.clip = TransformWorldToHClip(output.world);
                output.pool = (uv - .5) * float2(24.4, 41);
                return output;
            }

            // One diffuse reflection proxy for the Fitness south elevation, 33.55 m north
            // of this pool's centre. No reflected scene render or screen-space colour copy.
            half3 NorthFacade(float2 p, float3 ray, half3 sky, half3 irradiance)
            {
                float t = (33.55 - p.y) / max(ray.z, .001);
                float x = p.x + t * ray.x - 1.62;
                float h = .09 + t * ray.y;
                half wall = (1 - smoothstep(26.7, 27.5, abs(x))) * (1 - smoothstep(8.7, 9.35, h));
                half band = smoothstep(.8, 1.3, abs(frac((h - .7) / 4.2) - .5) * 4.2);
                half pier = 1 - smoothstep(.40, .48, abs(frac((x + 1.95) / 3.9) - .5));
                half3 glass = .24h * sky + half3(.048h, .12h, .15h) * irradiance;
                half3 building = lerp(glass, half3(.53h, .56h, .54h) * irradiance, max(band, 1 - pier));
                return lerp(sky, building, wall * .90h);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.pool;
                float2 d = float2(12.2, 20.5) - abs(p);
                float shore = min(d.x, d.y);
                float seconds = _Time.y;
                half3 a = SAMPLE_TEXTURE2D(_Ripple, sampler_Ripple, p / 6.8 + seconds * float2(.019, .012)).rgb;
                half3 b = SAMPLE_TEXTURE2D(_Ripple, sampler_Ripple, p.yx / 3.3 + seconds * float2(.008, -.026)).rgb;
                float2 slope = (a.rg - .5) * .113 + (b.gr - .5) * .067;
                slope *= smoothstep(0, .36, shore);
                float3 n = normalize(float3(slope.x, 1, slope.y));
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                float3 ray = reflect(-eye, n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1));
                half3 sunlit = sun.color * sun.shadowAttenuation * saturate(sun.direction.y);
                half3 ambient = SampleSH(half3(0, 1, 0));
                // PC uses Forward+ with blended probes, so unity_SpecCube0 isn't a per-object binding.
                half4 environment = SAMPLE_TEXTURECUBE_LOD(_GlossyEnvironmentCubeMap,
                    sampler_GlossyEnvironmentCubeMap, ray, PerceptualRoughnessToMipmapLevel(.21h));
                half3 sky = DecodeHDREnvironment(environment, _GlossyEnvironmentCubeMap_HDR);
                sky = NorthFacade(p, ray, sky, ambient + .18h * sunlit);

                // Recessed liner suggested above continuous ground. All submerged marks
                // are subdued and minified in the distance, with no transparent layers.
                float2 uv = p + slope * 1.35;
                float footprint = max(length(ddx(p)), length(ddy(p)));
                half detail = 1 - smoothstep(.035, .22, footprint);
                float2 joints = abs(frac(uv * 4) - .5);
                half seam = smoothstep(.465, .50, max(joints.x, joints.y)) * detail;
                float lane = abs(frac(uv.x / 2.8) - .5) * 2.8;
                float end = 18.7 - abs(uv.y);
                float aa = clamp(footprint, .015, .14);
                half stripe = 1 - smoothstep(.095 - aa, .095 + aa, min(max(lane, -end), max(abs(end), lane - .42)));
                stripe *= (1 - smoothstep(10.6, 11.1, abs(uv.x))) * (1 - smoothstep(.22, .64, footprint));
                half3 basin = lerp(half3(.071h, .264h, .220h), half3(.024h, .123h, .100h), smoothstep(.02, 2.3, shore));
                basin *= (.64h + .36h * smoothstep(.0, .16, shore)) * (1 - .16h * seam - .26h * stripe);
                half lens = (a.b * b.b + .18h * a.b) * detail;
                half3 color = basin * (ambient + sunlit * (.38h + .27h * lens));
                half fresnel = .036h + .89h * pow(1 - saturate(dot(n, eye)), 4.6);
                half glint = pow(saturate(dot(n, SafeNormalize(eye + sun.direction))), 340);
                color = lerp(color, sky, fresnel) + sunlit * (.74h * glint);
                half fog = InitializeInputDataFog(float4(i.world, 1), 0);
                return half4(MixFog(color, fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
