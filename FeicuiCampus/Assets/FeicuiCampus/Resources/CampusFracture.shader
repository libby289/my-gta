Shader "FeicuiCampus/Fracture"
{
    Properties
    {
        _BaseMap("Cladding", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Smoothness("Glaze", Range(0,1)) = .35
        _EmissionMap("Window mask", 2D) = "white" {}
        [HDR] _EmissionColor("Window light", Color) = (0,0,0,0)
        [HideInInspector] _Slice("Section", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags{ "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _EmissionColor;
        float4 _StrikeA, _StrikeB, _StrikeC, _Axis, _Wave, _Slice, _Envelope;
        float _Smoothness, _StrikeTime;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        struct Vertex { float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
        struct Varyings
        {
            float4 p:SV_POSITION;
            float3 rest:TEXCOORD0;
            float3 world:TEXCOORD1;
            half3 n:TEXCOORD2;
            float2 uv:TEXCOORD3;
            half2 progressFog:TEXCOORD4;
        };
        Varyings Build(Vertex v)
        {
            Varyings o;
            float3 p = TransformObjectToWorld(v.p);
            o.rest = p;
            o.n = TransformObjectToWorldNormal(v.n);
            float t = 0;
            if (_Slice.y > .5)
            {
                float mid = (_Slice.x + .5) / _Slice.y;
                float localTime = _Time.y - _Wave.x - abs(mid - _Wave.w) * _Wave.z - _Slice.w;
                t = saturate(localTime / _Wave.y);
                float d = t * t, height = p.y - _Envelope.z;
                float side = dot(p, _Axis.xyz) - (_Envelope.x + mid * _Envelope.y);
                float angle = _Slice.z * (.29 * d + .09 * sin(3.1416 * t));
                float si, co; sincos(angle, si, co);
                p += _Axis.xyz * (side * (co - 1) - height * si + _Slice.z * t * .74);
                p += _Axis.zyx * (_Slice.z * d * (1.15 + height * .067));
                p.y = _Envelope.z + (height * co + side * si) * (1 - .45 * d) - d * (_Envelope.w + 3);
            }
            o.world = p;
            o.p = TransformWorldToHClip(p);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.progressFog = half2(t, ComputeFogFactor(o.p.z));
            return o;
        }
        float hash(float2 p)
        {
            float3 p3=frac(p.xyx*float3(.1031,.1030,.0973));
            p3+=dot(p3,p3.yzx+33.33);return frac((p3.x+p3.y)*p3.z);
        }
        float rough(float2 p)
        {
            float2 a=floor(p), f=frac(p); f=f*f*(3-2*f);
            return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
        }
        float metric(float3 p,float4 s) { float3 d=p-s.xyz;return dot(d,d) / max(.0001,s.w*s.w) + (s.w<.001 ? 999 : 0); }
        float3 Fracture(Varyings i)
        {
            float3 p = i.rest;
            float2 a = float2(p.x + p.z * .91, p.y + p.x*.28 - p.z*.39);
            if (_Slice.y > .5)
            {
                clip(i.world.y - _Envelope.z + .08);
                float jag = (rough(a * .64)-.5)*1.64 + (rough(a * 3.81)-.5)*.43;
                float cell = saturate((dot(p, _Axis.xyz) - _Envelope.x + jag) / _Envelope.y) * _Slice.y;
                clip(.49999 - abs(min(cell, _Slice.y - .001) - (_Slice.x + .5)) - i.progressFog.x * .018);
            }
            float3 scores = float3(metric(p, _StrikeA),metric(p, _StrikeB),metric(p, _StrikeC));
            float d2 = min(scores.x,min(scores.y,scores.z));
            if (d2 > 8.5) return float3(3,0,.5);
            float3 offset=p-(scores.x==d2 ? _StrikeA.xyz : (scores.y==d2 ? _StrikeB.xyz : _StrikeC.xyz));
            float grain=rough(a*14.6);
            float roughness=(rough(a*1.72)-.5)*.39+(rough(a*5.2)-.5)*.18+(grain-.5)*.11;
            float dist = sqrt(d2)+roughness;
            clip(dist-.68);
            float2 dir = float2(offset.x+offset.z*.97,offset.y+offset.x*.16-offset.z*.25);
            float theta=atan2(dir.y,dir.x);
            float crack=abs(frac(theta*2.22817+.18*rough(a*1.72)+.055*grain+.15*sin(dist*5.1))-.5);
            float fissure=(1-smoothstep(.008,.031+fwidth(crack)*.4,crack))*(1-smoothstep(.9,2.45,dist));
            return float3(dist,fissure,grain);
        }
        half4 Depth(Varyings i):SV_Target { Fracture(i);return 0; }
        ENDHLSL
        Pass
        {
            Name "DamagedFacade"
            Tags{ "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Build
            #pragma fragment Shade
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            half4 Shade(Varyings i, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 f=Fracture(i);
                float edge = 1 - smoothstep(.72,1.02,f.x);
                float soot = (1-smoothstep(.8,1.84,f.x))*(.82+.18*f.z);
                float ember = exp(-max(0,_Time.y-_StrikeTime)*.96) * edge * smoothstep(.45,.93,f.z);
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb;
                albedo=lerp(albedo,half3(.20,.158,.12)*(.44+1.46*f.z),edge);
                albedo*= (1-.84*soot)*(1-.89*f.y)*(1-.58*i.progressFog.x);
                half3 n=NormalizeNormalPerPixel(i.n);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1,1,1,1));
                half3 radiance=sun.color*sun.distanceAttenuation*sun.shadowAttenuation;
                half3 shade=EvaluateAmbientProbeSRGB(n)+radiance*saturate(dot(n,sun.direction))*.59;
                float3 h=SafeNormalize(sun.direction+GetWorldSpaceNormalizeViewDir(i.world));
                half3 spec=radiance*pow(saturate(dot(n,h)),64)*_Smoothness*.18*(1-soot);
                half3 glow=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb*_EmissionColor.rgb*(1-soot)*(1-i.progressFog.x);
                half3 col=albedo*shade+spec+glow+half3(4.7,.62,.09)*ember;
                // The exterior has no room geometry. Expose its unlit inner faces
                // through the breach rather than the sky behind the entire building.
                if (!IS_FRONT_VFACE(side,true,false))
                    col=albedo*(.038+.075*f.z)+half3(.64,.085,.012)*ember;
                return half4(MixFog(col,i.progressFog.y),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags{ "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Build
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings i):SV_Target
            {
                Fracture(i);
                float3 n=normalize(i.n);
                #ifdef _GBUFFER_NORMALS_OCT
                    n=PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5));
                #endif
                return half4(n,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags{ "LightMode"="DepthOnly" } ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Build
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags{ "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Build
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
