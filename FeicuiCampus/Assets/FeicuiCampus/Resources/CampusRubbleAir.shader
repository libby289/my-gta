Shader "FeicuiCampus/Rubble air"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Mineral turbulence", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "GlassAndSilt"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct InputVertex
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 tint : COLOR;
                float3 uv : TEXCOORD0;
            };
            struct Air
            {
                float4 positionCS : SV_POSITION;
                float4 uvDepthFog : TEXCOORD0;
                half4 tint : TEXCOORD1;
                float2 flow : TEXCOORD2;
            };

            Air Vert(InputVertex v)
            {
                Air o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.uvDepthFog = float4(v.uv.xy, -TransformWorldToView(world).z, ComputeFogFactor(o.positionCS.z));
                half3 color = v.tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = SRGBToLinear(color);
                #endif
                Light sun = GetMainLight();
                half3 V = GetWorldSpaceNormalizeViewDir(world);
                // Negative U is a cut-glass mesh, not a billboard. Specular flashes rotate with it.
                if (v.uv.x < 0)
                {
                    half3 n = TransformObjectToWorldNormal(v.normalOS);
                    half3 r = reflect(-V, n);
                    half rim = 1 - saturate(abs(dot(n, V)));
                    half fresnel = rim * rim * rim;
                    half glint = pow(saturate(dot(r, sun.direction)), 82.0h);
                    half3 sky = EvaluateAmbientProbeSRGB(r) + half3(.17h, .26h, .34h) * saturate(.55h + r.y);
                    half3 lit = color * (.42h + .62h * sky) + sky * (.22h + .79h * fresnel);
                    lit += sun.color * (1.45h * glint + .22h * v.uv.y);
                    o.tint = half4(lit, saturate(.31h + .55h * fresnel + .49h * v.uv.y + glint));
                    o.flow = 0;
                }
                else
                {
                    half backlight = saturate(-dot(V, sun.direction));
                    half3 sky = EvaluateAmbientProbeSRGB(half3(0, 1, 0));
                    half3 scatter = sky * .78h + sun.color * (.14h + .24h * backlight * backlight);
                    o.tint = half4(color * scatter, v.tint.a);
                    float seed = v.uv.z;
                    o.flow = v.uv.xy * .76 + seed * float2(3.73, 2.1) + _Time.y * float2(.033, -.056);
                }
                return o;
            }

            half4 Frag(Air i) : SV_Target
            {
                float2 uv = i.uvDepthFog.xy;
                half4 col = i.tint;
                if (uv.x >= 0)
                {
                    float2 p = uv * 2 - 1;
                    half radius = saturate(1 - dot(p, p));
                    half curls = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, i.flow).r;
                    half fold = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, i.flow * 2.33 - _Time.y * .13).r;
                    half density = saturate(radius * 1.25h + curls * 1.36h + fold * .55h - 1.04h);
                    col.a *= density * smoothstep(0, .44h, radius);
                    col.rgb *= .60h + .62h * curls + .24h * fold;
                    // Soften intersections with the PC depth buffer and fade close to the lens.
                    float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                    float eye = i.uvDepthFog.z;
                    float gap = LinearEyeDepth(raw, _ZBufferParams) - eye;
                    col.a *= (raw > 0 && raw < 1) ? saturate(gap * 1.8) : 1;
                    col.a *= smoothstep(.16, 1.65, eye);
                }
                col.rgb = MixFog(col.rgb, i.uvDepthFog.w);
                return col;
            }
            ENDHLSL
        }
    }
}
