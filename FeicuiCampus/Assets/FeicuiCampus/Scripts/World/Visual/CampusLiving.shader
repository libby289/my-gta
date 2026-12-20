Shader "FeicuiCampus/Living surfaces"
{
    // Two authored atlases: double-sided cutout vegetation and the opaque skinned frog.
    // Reuse Lit's input layout, depth, normals, shadows and skinned motion vectors.
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Foliage cutout", Float) = 0
        _Cutoff ("Cutout", Range(0,1)) = 0.43
        [Normal] _BumpMap ("Normals", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Metal and gloss", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _AlphaToMask ("Alpha to coverage", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "LivingForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment Shade
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 Shade(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                Light sun = GetMainLight(data.shadowCoord);
                half3 V = data.viewDirectionWS;
                half3 L = sun.direction;
                half intoSun = saturate(-dot(V, L));
                #ifdef _ALPHATEST_ON
                    // The bottom left two tiles are bark and whitewash, never translucent.
                    half leaf = step(.25h, input.uv.y) + step(.5h, input.uv.x);
                    leaf = saturate(leaf);
                    float2 root = GetObjectToWorldMatrix()._m03_m23;
                    half season = frac(dot(root, float2(.15731, .09823)));
                    half3 canopy = lerp(half3(.82, .98, 1.03), half3(1.33, 1.06, .81), season);
                    surface.albedo *= lerp(1.0h, canopy, leaf);
                    // Leaves on a card are each oriented differently. Bias their shared normal
                    // toward the sky to keep a vertical card from turning into a black plane.
                    data.normalWS = normalize(data.normalWS + half3(0, .48h * leaf, 0));
                #endif
                InitializeBakedGIData(input, data);
                half3 N = data.normalWS;
                half3 irradiance = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation);
                #ifdef _ALPHATEST_ON
                    half back = saturate(.48h - dot(N, L));
                    data.bakedGI += leaf * (data.bakedGI * .19h + irradiance * half3(1.00, .84, .39)
                        * (.094h + .42h * intoSun * intoSun) * back);
                #else
                    // Smoothness from the rig's mask distinguishes the wet eyes from the matte body.
                    half eye = smoothstep(.47h, .74h, surface.smoothness);
                    half rim = 1.0h - saturate(dot(N, V));
                    half wrap = saturate(1.0h - abs(dot(N, L)));
                    half3 bounce = data.bakedGI * half3(.32, .27, .22);
                    data.bakedGI += (1.0h - eye) * (bounce + irradiance * half3(1.0, .57, .24)
                        * (.075h * wrap + .36h * rim * rim * intoSun));
                    half3 R = reflect(-V, N);
                    half sky = saturate(R.y);
                    surface.emission = data.bakedGI * (.18h + .58h * sky) * rim * rim * rim;
                    // Corneal highlights follow the reflected sky instead of being painted into UVs.
                    half3 high = normalize(V + half3(-.54, .86, .24));
                    half glint = pow(saturate(dot(R, high)), 138.0h);
                    surface.emission += eye * (data.bakedGI * sky * .25h + (data.bakedGI + .08h) * (4.6h * glint));
                #endif
                half3 rgb = UniversalFragmentPBR(data, surface).rgb;
                return half4(MixFog(rgb, data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
    FallBack "Universal Render Pipeline/Lit"
}
