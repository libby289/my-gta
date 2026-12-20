Shader "FeicuiCampus/Rubble"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Stone inclusions", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        struct InputVertex
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 tint : COLOR;
            float2 clock : TEXCOORD0;
        };

        struct Surface
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 ageBed : TEXCOORD2;
            half4 tintFog : TEXCOORD3;
        };

        // UV.y = 0 on flying chunks, -1 on the bed, positive settling height on each cut block.
        // URP supplies Time.time in _Time.y. The visible, SSAO, depth and caster passes all agree.
        Surface Form(InputVertex v)
        {
            Surface o;
            float3 p = v.positionOS;
            float age = v.clock.y == 0 ? 1.0 : _Time.y - v.clock.x;
            float t = saturate(age * 3.85);
            p.y *= t * (2.0 - t);
            p.y += max(0.0, v.clock.y) * (4.0 * t * (1.0 - t));
            o.ageBed = float2(age - .001, v.clock.y < 0 ? 1 : 0);
            o.positionWS = TransformObjectToWorld(p);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            half3 tint = v.tint.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                tint = SRGBToLinear(tint);
            #endif
            half contact = v.clock.y == 0 ? 1.0h : 0.56h + 0.44h * saturate(p.y * 2.8);
            o.tintFog = half4(tint * contact, ComputeFogFactor(o.positionCS.z));
            return o;
        }

        half4 Depth(Surface i) : SV_Target
        {
            clip(i.ageBed.x);
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "Fracture"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Form
            #pragma fragment Shade
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            half4 Shade(Surface i) : SV_Target
            {
                clip(i.ageBed.x);
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                float2 planeUV = i.positionWS.xz + i.positionWS.y * float2(.46, .82);
                half2 stone = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, planeUV * .77).rg;
                half4 fines = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, planeUV * .31 + .048 * stone.r);
                half grain = .55h + .31h * stone.r + .29h * stone.g + .30h * fines.r;
                grain *= lerp(1.0h, .41h + .45h * fines.b + .39h * fines.a, i.ageBed.y);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1,1,1,1));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half diffuse = saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation;
                half3 light = EvaluateAmbientProbeSRGB(n) * ao.indirectAmbientOcclusion;
                light += sun.color * (diffuse * ao.directAmbientOcclusion * .76h);
                half3 rgb = i.tintFog.rgb * grain * light;
                return half4(MixFog(rgb, i.tintFog.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Form
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Surface i) : SV_Target
            {
                clip(i.ageBed.x);
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    n = PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5));
                #endif
                return half4(n, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Form
            #pragma fragment Depth
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Surface Cast(InputVertex v)
            {
                Surface o = Form(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - o.positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float3 biased = ApplyShadowBias(o.positionWS, o.normalWS, lightDir);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(biased));
                return o;
            }
            ENDHLSL
        }
    }
}
