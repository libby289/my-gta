Shader "FeicuiCampus/JadeJetExhaust"
{
    Properties
    {
        [NoScaleOffset] _Flow ("Tileable eddies", 2D) = "gray" {}
        [HideInInspector] _Drive ("Throttle, boost, ignition, time", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "JadeExhaust"
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Draw heat first, then emission, then the two smoke strips, all in the same mesh.
            Blend One OneMinusSrcAlpha
            Cull Back ZWrite Off ZTest LEqual ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Flow);
            SAMPLER(sampler_Flow);
            CBUFFER_START(UnityPerMaterial)
                float4 _Drive;
            CBUFFER_END

            struct Attributes
            {
                float3 centre : POSITION;
                float4 shape : TEXCOORD0; // nozzle-space corner or world tangent; 0 heat, 1 fire, 2 smoke
                float4 data : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 shape : TEXCOORD0;
                float4 data : TEXCOORD1;
                float3 ray : TEXCOORD2;
                float2 depthFog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 pos = TransformObjectToWorld(v.centre);
                o.shape = v.shape;
                o.data = v.data;
                o.ray = 0.0;
                if (v.shape.w < 1.5)
                {
                    // The proxy's +Z is down the plume, opposite the aircraft's forward axis.
                    float3 x = TransformObjectToWorldDir(float3(1,0,0));
                    float3 y = TransformObjectToWorldDir(float3(0,1,0));
                    float3 z = TransformObjectToWorldDir(float3(0,0,-1));
                    pos += x * v.shape.x + y * v.shape.y + z * v.shape.z;
                    float3 eyeRay = -GetWorldSpaceViewDir(pos);
                    o.ray = float3(dot(eyeRay,x), dot(eyeRay,y), dot(eyeRay,z));
                }
                else
                {
                    float3 lateral = cross(v.shape.xyz, GetWorldSpaceNormalizeViewDir(pos));
                    float projected = length(lateral);
                    pos += lateral * (v.data.x / max(projected, 0.001));
                    o.data.x = sign(v.data.x);
                    o.data.w *= smoothstep(0.015, 0.22, projected);
                }
                o.positionCS = TransformWorldToHClip(pos);
                o.depthFog = float2(-TransformWorldToView(pos).z, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float3 Flow(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Flow, sampler_Flow, uv).rgb - 0.5;
            }

            float SceneDepth(float2 uv)
            {
                if (_CameraDepthTexture_TexelSize.z < 4.0) return 1e5;
                float raw = SampleSceneDepth(uv);
                return unity_OrthoParams.w == 0 ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            // One shaded front face per sight line. Stop at the far slab or the first opaque surface.
            float PathLength(float3 p, float3 ray, float4 box, float available)
            {
                float3 lo = float3(-box.y, -box.y, box.z);
                float3 hi = float3(box.y, box.y, box.x);
                float3 span = abs(lerp(lo, hi, step(0.0, ray)) - p) / max(abs(ray), 0.00001);
                return max(0.0, min(available, min(span.x, min(span.y, span.z))));
            }

            half4 Heat(Varyings i, float3 ray, float path, float2 screenUV)
            {
                float3 p = i.shape.xyz;
                float lateral = dot(ray.xy, ray.xy);
                float closest = clamp(-dot(p.xy, ray.xy) / max(0.0001, lateral), 0.0, path);
                p += ray * lerp(0.5 * path, closest, smoothstep(0.0, 0.09, lateral));
                float t = saturate(p.z / i.data.x);
                float angle = i.data.w;
                float2 uv = float2(p.z * 0.36 - _Drive.w * 1.42, angle + p.y * 1.28 + p.x * 0.63);
                float3 a = Flow(uv + float2(p.x * 0.23, _Drive.w * 0.13));
                float3 b = Flow(float2(p.x - p.y * 0.75, p.z * 0.83 - _Drive.w * 2.13) + a.rg * 0.27 + angle);
                float2 drift = a.rg + b.gb * 0.62;
                float radius = length(p.xy + 0.12 * drift * t);
                float width = 0.28 + 0.20 * t;
                float envelope = (1.0 - smoothstep(0.28 * width, width, radius)) * smoothstep(0.0, 0.075, t)
                    * (1.0 - smoothstep(0.27, 1.0, t)) * saturate(path * 3.5) * _Drive.z;
                float energy = 0.25 + 0.55 * _Drive.x + 0.53 * _Drive.y;
                float glow = exp2(-24.0 * dot(p.xy,p.xy)) * (1.0 - t) * envelope;
                half4 result = half4(half3(0.055h, 0.126h, 0.335h) * glow * energy, 0);
                // Mobile / cameras without an opaque copy get the glow only, never a black ribbon.
                if (_CameraOpaqueTexture_TexelSize.z > 4.0 && envelope > 0.001)
                {
                    float2 offset = drift * (0.012 * energy * envelope * saturate(10.0 / max(1.0, i.depthFog.x)));
                    offset.x *= _ScaledScreenParams.y / _ScaledScreenParams.x;
                    float2 warped = saturate(screenUV + offset);
                    float front = saturate((SceneDepth(warped) - i.depthFog.x) * 4.0);
                    half alpha = 0.76h * envelope * front;
                    result += half4(SampleSceneColor(warped) * alpha, alpha);
                }
                return result;
            }

            half3 Fire(Varyings i, float3 ray, float path)
            {
                float power = _Drive.x, boost = _Drive.y, time = _Drive.w, seed = i.data.w;
                float3 origin = i.shape.xyz;
                float3 light = 0.0;
                // Short bounded integration: the blue recirculation layer, shock cells and entrained
                // orange filaments have different radii. The pilot ring stays readable directly aft.
                const int taps = 5;
                [unroll] for (int j = 0; j < taps; j++)
                {
                    float3 p = origin + ray * (path * ((j + 0.5) / taps));
                    float t = saturate(p.z / i.data.x);
                    float2 uv = float2(p.z * 0.51 - time * 1.95, seed + p.y * 2.37 + p.x * 1.33);
                    float3 n = Flow(uv + float2(p.x * 0.61, time * 0.24));
                    float radius = length(p.xy + n.rg * (0.013 + t * t * 0.245));
                    float cells = p.z * (2.42 - boost * 0.84) * (1.0 - 0.13 * t);
                    float diamond = abs(frac(cells + 0.06 * n.r + seed * 0.047) * 2.0 - 1.0);
                    float width = (0.207 + 0.018 * boost) * (1.0 - 0.48 * t) * (0.91 + 0.17 * diamond);
                    float r = radius / width;
                    float end = (1.0 - smoothstep(0.43, 1.0, t - n.b * 0.68 * t)) * saturate(8.0 - t * 8.0);
                    float density = smoothstep(-0.13, 0.035, p.z) * end;
                    float core = 1.0 - smoothstep(0.08, 0.21 + diamond * 0.66, r);
                    float crest = r - (0.12 + 0.63 * diamond);
                    float shock = exp2(-48.0 * crest * crest) * (0.26 + power + boost);
                    float veil = r - (0.9 + n.b * 0.38);
                    float outer = exp2(-13.0 * veil * veil) * saturate(0.57 + n.g * 1.9);
                    float3 inner = lerp(float3(0.08,0.36,1.15), float3(0.22,0.14,0.96), t);
                    float3 rim = lerp(float3(0.13,0.32,0.96), float3(1.29,0.39,0.084),
                        saturate(0.13 + boost * 0.44 + t * 0.61 + n.r));
                    light += (inner * exp2(-2.3 * r*r) + float3(0.87,1.41,2.12) * core
                        + float3(0.38,0.76,1.0) * shock + rim * outer) * density;
                }
                light *= min(path, 0.76) * ((0.68 + 1.28 * power + 0.63 * boost) / taps);
                if (ray.z < -0.001)
                {
                    float hit = (0.008 - origin.z) / ray.z;
                    float r = length(origin.xy + ray.xy * hit);
                    float edge = (r - 0.191) * 42.0;
                    float ring = exp2(-edge * edge) * 1.48 + exp2(-r*r * 65.0) * (0.6 + power);
                    light += float3(1.62,0.46,0.085) * ring * smoothstep(0.0,0.2,-ray.z) * step(0.0,hit) * step(hit,path);
                }
                return light * _Drive.z;
            }

            half4 Vapour(Varyings i, float clearance)
            {
                float across = i.data.x, age = i.data.z;
                float2 uv = float2(i.data.y * 0.061, across * 0.23 + age * 0.16);
                float3 n = Flow(uv);
                float3 curl = Flow(uv.yx * 2.16 + n.rg * 0.29 - age * float2(0.33, 0.16));
                float turbulence = n.b + 0.57 * curl.b;
                float radial = abs(across + (n.r + curl.g * 0.68) * (0.38 + age * 0.61));
                float body = 1.0 - smoothstep(0.025, 0.86, radial - turbulence * 0.33);
                float density = body * saturate(0.67 + turbulence * 1.82) * saturate((1.0 - abs(across)) * 5.0);
                half alpha = density * i.data.w * saturate(clearance * 2.7) * smoothstep(0.65, 2.6, i.depthFog.x);
                half sun = saturate(dot(_MainLightColor.rgb, half3(0.23h,0.62h,0.15h)));
                half3 tint = lerp(half3(0.16h,0.19h,0.24h),half3(0.57h,0.67h,0.76h),sun);
                tint *= 0.81h + 0.49h * turbulence + 0.24h * radial;
                return half4(tint * alpha, alpha);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float clearance = SceneDepth(uv) - i.depthFog.x;
                half4 layer;
                // Uniform per primitive: a long smoke strip must not pay for five fire samples.
                UNITY_BRANCH if (i.shape.w > 1.5)
                {
                    layer = Vapour(i, clearance);
                    layer.rgb = MixFogColor(float3(layer.rgb), float3(unity_FogColor.rgb) * layer.a, i.depthFog.y);
                }
                else
                {
                    float3 ray = SafeNormalize(i.ray);
                    float available = clearance * (unity_OrthoParams.w == 0 ? length(i.ray) / max(0.01, i.depthFog.x) : 1.0);
                    float path = PathLength(i.shape.xyz, ray, i.data, available);
                    UNITY_BRANCH if (i.shape.w < 0.5) layer = Heat(i, ray, path, uv);
                    else layer = half4(Fire(i, ray, path), 0);
                    // Refracted scene colour already includes fog; fade its contribution instead of fogging twice.
                    layer *= MixFogColor(float3(1,1,1), float3(0,0,0), i.depthFog.y).x;
                }
                return layer * smoothstep(0.16, 0.74, i.depthFog.x);
            }
            ENDHLSL
        }
    }
}
