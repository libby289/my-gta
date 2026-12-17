Shader "FeicuiCampus/GardenWater/Pool"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15" "DisableBatching"="True" }
        Pass
        {
            Name "Library pool"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tint : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Negative V denotes water. Keep stems fixed near the surface.
                float tip = max(0, v.pos.y - .27);
                v.pos.xz += float2(.047, .021) * tip * tip * sin(1.4 * _Time.y + dot(v.pos.xz, float2(.8, .4)));
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tint = SRGBToLinear(v.tint.rgb);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            float wedge(float2 a, float2 b) { return a.x * b.y - a.y * b.x; }

            // Reflect the three facing walls of Signature/library.py without another camera.
            // hit contains ray distance, metres along the facade and a flag for the entrance.
            void Wall(float2 p, float2 d, float2 a, float2 b, float entry, inout float3 hit)
            {
                float2 span = b - a;
                float det = wedge(d, span);
                if (abs(det) < .0001) return;
                float t = wedge(a - p, span) / det;
                float u = wedge(a - p, d) / det;
                if (t > 0 && t < hit.x && u >= 0 && u <= 1)
                    hit = float3(t, u * length(span), entry);
            }

            half3 CourtReflection(float3 world, float3 ray, half3 sky, half3 ambient, half3 light)
            {
                float3 p = TransformWorldToObject(world);
                float3 d = TransformWorldToObjectDir(ray);
                float3 hit = float3(160, 0, 0);
                float2 left = float2(-15.679, 0), right = float2(15.679, 0);
                Wall(p.xz, d.xz, float2(-22.526, -43.996), left, 0, hit);
                Wall(p.xz, d.xz, left, right, 1, hit);
                Wall(p.xz, d.xz, right, float2(44.749, -35.925), 0, hit);
                float h = p.y + d.y * hit.x;
                if (hit.x >= 160 || h > 20.45) return sky;

                // Soft bands follow the four storeys and stone piers. Omit fine mullions at this scale.
                float band = abs(frac((h - 3.155) / 4.89 + .5) - .5) * 4.89;
                half glazing = (1 - smoothstep(.98, 1.52, band)) * smoothstep(1.26, 1.94, h);
                glazing *= smoothstep(.0, .10, abs(frac(hit.y / 6.0 + .5) - .5));
                half portal = hit.z * (1 - smoothstep(3.4, 5.1, abs(hit.y - 15.679))) * (1 - smoothstep(3.4, 4.6, h));
                half3 wall = half3(.53h, .49h, .43h) * (ambient * .88h + light * .18h);
                half3 windows = .18h * sky + half3(.08h, .14h, .17h) * ambient;
                half3 facade = lerp(wall, windows, max(glazing, portal));
                return lerp(lerp(facade, sky, .13h), sky, smoothstep(19.7, 20.45, h));
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light = sun.color * sun.shadowAttenuation;
                half3 ambient = SampleSH(half3(0, 1, 0));
                if (i.uv.y >= 0)
                {
                    half3 n = SafeNormalize(i.normal);
                    half through = abs(dot(n, sun.direction));
                    half3 plant = i.tint * (ambient * .88h + light * (.14h + .76h * through));
                    return half4(MixFog(plant, i.fog), 1);
                }

                float2 p = i.world.xz;
                float t = _Time.y;
                float footprint = max(length(ddx(p)), length(ddy(p)));
                float fine = 1 - smoothstep(.035, .30, footprint);
                float a = dot(p, float2(2.14, 1.54)) + .60 * sin(p.y * .7 + t * .53) - t * 1.32;
                float b = dot(p, float2(-1.9, 4.13)) + .82 * sin(a * .42) - t * 1.64;
                float c = dot(p, float2(9.5, 5.1)) + 1.52 * cos(b) - t * 2.12;
                float2 slope = float2(.028, .018) * cos(a) + float2(-.016, .026) * cos(b)
                             + fine * float2(.012, .006) * cos(c);
                float3 n = normalize(float3(slope.x, 1, slope.y));
                float3 eye = SafeNormalize(GetCameraPositionWS() - i.world);
                float facing = saturate(dot(eye, n));
                half fresnel = .035h + .84h * pow(1 - facing, 4.3);
                // Use the sky probe here. The main lake's planar reflection has a different height.
                float3 ray = reflect(-eye, n);
                half3 sky = GlossyEnvironmentReflection(ray, .18h, 1.0h);
                sky = CourtReflection(i.world, ray, sky, ambient, light);
                float depth = saturate(i.uv.x);
                float2 tile = (p + slope * (.54 + .5 * depth)) * 2.6;
                float2 joint = abs(frac(tile) - .5);
                half seams = smoothstep(.47, .50, max(joint.x, joint.y)) * fine;
                half caustic = pow(saturate(.49 + .24 * sin(b + c * .23) + .26 * sin(a - b)), 7);
                half3 bed = lerp(half3(.135, .244, .164), half3(.018, .097, .092), smoothstep(0, 1, depth));
                bed *= (.68h + .32h * smoothstep(.0, .105, depth)) * (1 - .22h * seams);
                bed *= ambient + light * (.32h + .40h * caustic);
                half glint = pow(saturate(dot(n, SafeNormalize(eye + sun.direction))), 156);
                half3 color = lerp(bed, sky + ambient * .13h, fresnel) + light * glint * .78h;
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
