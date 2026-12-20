Shader "FeicuiCampus/CampusSky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Linear cloud panorama", 2D) = "white" {}
        _CloudTint ("Cloud tint", Color) = (1,1,1,1)
        _Horizon ("Horizon", Color) = (.68,.75,.8,1)
        _LightTint ("Sun or moon", Color) = (1,.92,.8,1)
        _LightDirection ("Direction to light", Vector) = (0,1,0,0)
        _Exposure ("Cloud exposure", Float) = 1
        _Halo ("Scattered light", Float) = .5
        _Disc ("Disc intensity", Float) = 6
        _Night ("Night sky", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                float4 _CloudTint, _Horizon, _LightTint, _LightDirection;
                float _Exposure, _Halo, _Disc, _Night;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w;
                o.direction = positionOS;
                return o;
            }

            // Zenith-centred projection avoids a star seam at the panorama wrap.
            float Stars(float3 dir)
            {
                float2 p = 155.0 * dir.xz / (1.0 + max(0, dir.y));
                float3 h = frac(floor(p).xyx * float3(.1031, .1030, .0973));
                h += dot(h, h.yzx + 33.33);
                float3 r = frac((h.xxy + h.yzz) * h.zyx);
                float2 delta = frac(p) - .18 - .64 * r.xy;
                float width = max(.034, length(fwidth(p)) * .39);
                float lobe = exp2(-dot(delta, delta) / (width * width));
                return lobe * saturate(.058 / width) * smoothstep(.965, 1, r.z)
                    * smoothstep(.10, .42, dir.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.direction);
                // Keep the cloud bank in the western sky. Wrap the derivatives at the meridian.
                float2 uv = DirectionToLatLongCoordinate(dir);
                uv.x += .417;
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float3 raw = SAMPLE_TEXTURE2D_GRAD(_Clouds, sampler_Clouds, uv, dx, dy).rgb;

                // The HDR photograph contains a fixed midday sun. Compress its hot core
                // before adding a single disc aligned with the actual directional light.
                float3 clouds = min(raw, 2.6);
                clouds = clouds / (1.0 + .49 * clouds) * _CloudTint.rgb * _Exposure;
                float haze = exp2(-12.0 * abs(dir.y));
                float3 sky = lerp(clouds, _Horizon.rgb, haze);
                float radius = length(dir - _LightDirection.xyz);
                float cloudCover = smoothstep(.17, .86, raw.r);
                if (_Night > .5)
                {
                    // Moonlit silver edges; city haze and opaque cloud suppress the stars.
                    sky += float3(.58, .72, .98) * (1 - cloudCover) * Stars(dir) * .46;
                    sky += _LightTint.rgb * cloudCover * exp2(-5.6 * radius) * .048;
                }
                float edge = max(fwidth(radius) * .6, .0005);
                float disc = 1.0 - smoothstep(.0047 - edge, .0047 + edge, radius);
                float aureole = exp2(-6.0 * radius) + .6 * exp2(-36.0 * radius);
                // A low sun lights a wider band of haze along the horizon.
                float lowSun = saturate(1.0 - 2.2 * _LightDirection.y);
                float amber = lowSun * exp2(-1.9 * radius - 5.5 * abs(dir.y - .165));
                sky += _LightTint.rgb * amber * (.12 + .55 * cloudCover) * (1.0 - haze);
                aureole += lowSun * exp2(-2.7 * radius - 9.0 * abs(dir.y - .076));
                sky += _LightTint.rgb * (_Halo * aureole + _Disc * disc * (1.0 - .68 * cloudCover));
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
