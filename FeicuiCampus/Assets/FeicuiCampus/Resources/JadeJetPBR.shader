Shader "FeicuiCampus/Jade Jet PBR"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint and opacity", Color) = (1,1,1,1)
        [HDR] _EmissionColor ("Light", Color) = (0,0,0,0)
        _Metallic ("Metallic", Float) = 1
        _Smoothness ("Smoothness", Float) = 1
        _Finish ("0 trim, 1 airframe, 2 canopy", Float) = 0
        _BaseMap ("Albedo", 2D) = "white" {}
        [NoScaleOffset] _MetallicGlossMap ("Metallic (R), smoothness (A)", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Tangent normal", 2D) = "bump" {}
        [NoScaleOffset] _OcclusionMap ("AO (G)", 2D) = "white" {}
        [NoScaleOffset] _WearMap ("Bare alloy (R)", 2D) = "black" {}
        [NoScaleOffset] _GlassMap ("Glass and clearcoat (A)", 2D) = "white" {}
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor;
            half _Metallic, _Smoothness, _Finish;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Airframe"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex JetVertex
            #pragma fragment JetFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // The five airframe maps share Repeat / trilinear / 8x AF import settings.
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_WearMap);
            TEXTURE2D(_GlassMap); SAMPLER(sampler_GlassMap);

            struct Vertex
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Pixel
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 tangentWS : TEXCOORD2;
                half3 bitangentWS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half4 fogAndLight : TEXCOORD5;
            };

            Pixel JetVertex(Vertex v)
            {
                Pixel o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.bitangentWS = n.bitangentWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogAndLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, n.normalWS));
                return o;
            }

            half4 JetFragment(Pixel i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                SurfaceData s = (SurfaceData)0;
                s.albedo = _BaseColor.rgb;
                s.metallic = _Metallic;
                s.smoothness = _Smoothness;
                s.normalTS = half3(0, 0, 1);
                s.emission = _EmissionColor.rgb;
                s.occlusion = 1;
                s.alpha = _BaseColor.a;

                // Uniform per material. Seats, tires and lamps do not fetch any of the large maps.
                UNITY_BRANCH if (_Finish > 1.5h)
                {
                    half4 glass = SAMPLE_TEXTURE2D(_GlassMap, sampler_GlassMap, i.uv);
                    s.albedo *= glass.rgb;
                    s.smoothness = lerp(0.42h, _Smoothness, glass.a);
                    s.metallic *= glass.a;
                    n *= IS_FRONT_VFACE(face, 1.0h, -1.0h);
                    half rim = Pow4(1.0h - saturate(dot(view, n)));
                    // Keep the view through the inside clear. Coat scratches are not holes.
                    s.alpha = lerp(s.alpha, 0.63h, rim) * IS_FRONT_VFACE(face, 1.0h, 0.18h);
                }
                else if (_Finish > 0.5h)
                {
                    half4 metal = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, i.uv);
                    half wear = 0.34h * SAMPLE_TEXTURE2D(_WearMap, sampler_BaseMap, i.uv).r;
                    s.albedo *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                    s.albedo = lerp(s.albedo, half3(0.51h, 0.60h, 0.65h), wear);
                    s.metallic = lerp(saturate(metal.r * _Metallic), 0.92h, wear);
                    s.smoothness = metal.a * _Smoothness;
                    s.occlusion = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, i.uv).g;
                    s.normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv));
                    n = NormalizeNormalPerPixel(TransformTangentToWorld(s.normalTS,
                        half3x3(i.tangentWS, i.bitangentWS, i.normalWS)));
                }

                InputData lighting = (InputData)0;
                lighting.positionWS = i.positionWS;
                lighting.positionCS = i.positionCS;
                lighting.normalWS = n;
                lighting.viewDirectionWS = view;
                lighting.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                lighting.bakedGI = EvaluateAmbientProbeSRGB(n);
                lighting.vertexLighting = i.fogAndLight.yzw;
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                half4 color = UniversalFragmentPBR(lighting, s);
                return half4(MixFog(color.rgb, i.fogAndLight.x), s.alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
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
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
}
