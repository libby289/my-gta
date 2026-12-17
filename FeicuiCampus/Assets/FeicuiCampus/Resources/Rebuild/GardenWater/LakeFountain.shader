Shader "FeicuiCampus/GardenWater/LakeFountain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-5" "DisableBatching"="True" }
        Pass
        {
            Name "Liren south fountain"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 source : POSITION;
                float4 corner : TEXCOORD0;    // signed width, age or height, kind, phase
                float4 launch : TEXCOORD1;    // initial velocity in m/s, half width in metres
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
                half fade : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float kind = v.corner.z;
                float seed = v.corner.w;
                float width = v.launch.w;
                float clock = _Time.y;
                float3 p = TransformObjectToWorld(v.source);
                float3 eye = GetCameraPositionWS();
                o.uv = v.corner;
                float fade = 1;
                if (kind > 1.5 && kind < 2.5)
                {
                    // Surface froth and overlapping impact rings share the sprite draw.
                    p.xz += v.corner.xy * width;
                    p.y += .023;
                }
                else
                {
                    float3 velocity = v.launch.xyz;
                    float life = 2 * velocity.y / 9.81;
                    float age = kind < .5 ? v.corner.y : frac(clock / life + seed);
                    float elapsed = age * life;
                    p += velocity * elapsed;
                    p.y -= 4.905 * elapsed * elapsed;
                    float flow = (elapsed - clock) * 13.7 + seed * 6.283185;
                    p.xz += (.018 + .018 * age) * sin(3.141593 * age) * float2(sin(flow), cos(flow * .73));
                    velocity.y -= 9.81 * elapsed;
                    float3 ray = eye - p;
                    float3 across = SafeNormalize(cross(ray, velocity));
                    if (kind < .5)
                    {
                        // Widen slightly near the apex as the vertical speed falls.
                        p.y += .008 * v.launch.y * sin(3.141593 * age)
                             * sin(clock * 2.84 + seed * 6.283185);
                        float pulse = 1 + .14 * sin(flow * 2) + .08 * sin(flow * 5.17);
                        float radius = width * pulse * (1 + .48 * sin(3.141593 * age));
                        p += v.corner.x * across * radius;
                        o.uv.w = flow;
                    }
                    else
                    {
                        float3 along = SafeNormalize(cross(across, ray));
                        fade = smoothstep(.0, .055, age) * (1 - smoothstep(.94, 1, age));
                        float stretch = 1.05 + .22 * length(velocity);
                        if (kind > 2.5)
                        {
                            fade = smoothstep(.22, .47, age) * (1 - smoothstep(.55, .85, age));
                            width *= fade;
                            stretch = 1.05;
                        }
                        p += width * (v.corner.x * across + v.corner.y * stretch * along);
                    }
                }
                float d = distance(p, eye);
                o.fade = fade * smoothstep(.20, .86, d) * (1 - smoothstep(97, 175, d));
                o.pos = TransformWorldToHClip(p);
                Light sun = GetMainLight();
                half backlit = pow(saturate(dot(SafeNormalize(p - eye), sun.direction)), 5);
                half3 scatter = SampleSH(half3(0,1,0)) * .70h + sun.color * (.45h + .46h * backlit);
                o.color = MixFog(half3(.81h,.96h,1.0h) * scatter, ComputeFogFactor(o.pos.z));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.uv.xy;
                half opacity;
                half glint = 1;
                if (i.uv.z < .5)
                {
                    float flow = i.uv.w;
                    float streak = sin(flow * 6.13 + q.x * 4.9) * sin(flow * 2.37 - q.x * 8.3);
                    float edge = 1 - smoothstep(.36, 1., abs(q.x));
                    float gaps = .72 + .23 * sin(flow * 3.4) + .21 * streak;
                    float crown = 1 - smoothstep(.025, .185, abs(q.y - .5));
                    opacity = edge * lerp(.77, .49, smoothstep(.22, .88, q.y)) * gaps * (1 - .33 * crown);
                    glint = .86h + .32h * streak + .28h * abs(q.x);
                }
                else if (i.uv.z < 1.5)
                {
                    opacity = (1 - smoothstep(.08, 1., dot(q, q))) * .72;
                    glint = 1.18h;
                }
                else if (i.uv.z > 2.5)
                {
                    half mist = saturate(1 - dot(q, q));
                    opacity = .074h * mist * mist;
                }
                else
                {
                    float t = _Time.y + i.uv.w * 6.28;
                    float r = length(q);
                    float fleck = sin(q.x * 32. + t * 3.4) * cos(q.y * 43. - t * 4.1);
                    float ripple = cos(r * 26. - t * 5.6 + fleck * .54);
                    float ring = smoothstep(.69, 1., ripple) * (1 - smoothstep(.24, .98, r));
                    float foam = (1 - smoothstep(.04, .49, r)) * (.6 + .27 * fleck);
                    opacity = .29 * ring + foam;
                    glint = .86h + .18h * fleck;
                }
                return half4(i.color * glint, saturate(opacity * i.fade));
            }
            ENDHLSL
        }
    }
}
