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
        // (world cut Y, mode 1 = standing shell / 2 = fallen chunk, ground Y, jag amplitude). Zero = off.
        [HideInInspector] _Cut("Section cut", Vector) = (0,0,0,0)
        // 2D cell grid overrides, written per renderer through a MaterialPropertyBlock.
        [HideInInspector] _Axis("Long axis (xyz), chunk upper cut (w)", Vector) = (0,0,0,0)
        [HideInInspector] _Wave("Fall wave", Vector) = (0,0,0,0)
        [HideInInspector] _Envelope("Standing / chunk envelope", Vector) = (0,0,0,0)
        [HideInInspector] _Grid("Cell grid (tiers, bays, minY, tierHeight)", Vector) = (0,0,0,0)
        [HideInInspector] _Span("Chunk bay strip S range", Vector) = (0,0,0,0)
        [HideInInspector] _DeadA("Collapsed cells 0..31", Vector) = (0,0,0,0)
        [HideInInspector] _DeadB("Collapsed cells 32..63", Vector) = (0,0,0,0)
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
        float4 _StrikeA, _StrikeB, _StrikeC, _StrikeD, _StrikeE, _StrikeF, _Axis, _Wave, _Slice, _Envelope, _Cut;
        // ---- 2D cell grid (zero everywhere on a one-cell building: legacy behaviour) ----
        // _Grid  = (tierCount, bayCount, boundsMinY, tierHeight); cell c = tier * bayCount + bay.
        // _DeadA = collapsed bitmap, cells 0..31 packed as 4 byte-valued floats (word = c >> 3,
        //          bit = c & 7; byteVal = sum of bit * 2^bit). _DeadB holds cells 32..63 (unused
        //          while cells <= 32 but defined).
        // _Axis  = world long-axis unit vector (1,0,0) or (0,0,1) in xyz; w = chunk upper cut Y.
        // Standing shell (multi-cell): _DeadA/_DeadB = bitmap, _Cut = 0, _Slice = 0,
        //          _Envelope = (longLowS, longExtent, boundsMinY, height), so bayWidth = y / _Grid.y.
        // Fallen chunk: _Cut = (cutY, 2, ground, jag), _Slice = (slice, count, sign, jitter),
        //          _Envelope = (bayLowS, bayWidth, cutY, stripHeight),
        //          _Span = (bayLowS, bayHighS) bay strip in world S (zero = whole building, legacy).
        float4 _Grid, _DeadA, _DeadB, _Span;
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
        float3 RotateAroundAxis(float3 value, float3 axis, float angle)
        {
            float s, c;
            sincos(angle, s, c);
            return value * c + cross(axis, value) * s + axis * dot(axis, value) * (1 - c);
        }
        Varyings Build(Vertex v)
        {
            Varyings o;
            float3 p = TransformObjectToWorld(v.p);
            float3 normal = TransformObjectToWorldNormal(v.n);
            o.rest = p;
            float t = 0;
            if (_Slice.y > .5)
            {
                // A broken chunk only animates vertices above its cut plane; the rest stay put
                // at rest and are discarded by Fracture().
                if (_Cut.y < 1.5 || p.y >= _Cut.x)
                {
                    float mid = (_Slice.x + .5) / _Slice.y;
                    float localTime = _Time.y - _Wave.x - abs(mid - _Wave.w) * _Wave.z - _Slice.w;
                    t = saturate(localTime / _Wave.y);
                    // Hold the broken mass for a fraction of a second, then ease into a heavy
                    // rotation and drop. This reads as a support failure instead of a linear slide.
                    float stage = saturate((t - .10) / .90);
                    float eased = stage * stage * (3.0 - 2.0 * stage);
                    float d = eased * eased, height = p.y - _Envelope.z;
                    float side = dot(p, _Axis.xyz) - (_Envelope.x + mid * _Envelope.y);
                    float angle = _Slice.z * (.12 * eased + .23 * d + .045 * sin(3.1416 * eased));
                    float si, co; sincos(angle, si, co);
                    // Rotate the shading normal with the same dominant roll as the
                    // falling mass. Without this, specular highlights stay attached to
                    // the original facade and read as temporal flicker rather than weight.
                    normal = RotateAroundAxis(normal, normalize(_Axis.xyz), angle);
                    float sway = sin(localTime * 5.7 + mid * 9.3) * .035 * (1.0 - eased);
                    p += _Axis.xyz * (side * (co - 1) - height * si + _Slice.z * (.52 * eased + sway));
                    p += _Axis.zyx * (_Slice.z * d * (.82 + height * .052));
                    // A raised section falls from the break line to below the building's base.
                    float drop = _Cut.y > 1.5 ? _Envelope.z + _Envelope.w : _Envelope.w;
                    p.y = _Envelope.z + (height * co + side * si) * (1 - .45 * d) - d * (drop + 3);
                }
            }
            o.n = normalize(normal);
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
        // One collapsed-cell bit (c = tier * bayCount + bay). Byte-packed in float4s so no
        // integer bit operations or >2^24 precision are needed.
        float DeadBit(float c)
        {
            float w = floor(c * .125), bit = c - w * 8.0;
            float byteVal = w < .5 ? _DeadA.x : (w < 1.5 ? _DeadA.y : (w < 2.5 ? _DeadA.z : (w < 3.5 ? _DeadA.w
                          : (w < 4.5 ? _DeadB.x : (w < 5.5 ? _DeadB.y : (w < 6.5 ? _DeadB.z : _DeadB.w))))));
            return fmod(floor(byteVal / exp2(bit)), 2.0);
        }
        float DeadAny()
        {
            return _DeadA.x + _DeadA.y + _DeadA.z + _DeadA.w + _DeadB.x + _DeadB.y + _DeadB.z + _DeadB.w;
        }
        // The standing shell of a multi-cell building: a collapsed-cell bitmap is present and
        // neither the chunk slice (_Slice) nor the legacy global cut (_Cut) is active.
        bool StandingGrid()
        {
            return DeadAny() > .5 && _Slice.y < .5 && _Cut.y < .5;
        }
        // x = 1 when this fragment's cell has collapsed (clipped), y = exposed-slab band mask
        // where the cell borders a collapsed tier above or a collapsed bay beside it.
        float2 StandingCell(float3 p, float2 a)
        {
            float bays = max(1.0, _Grid.y), tiers = max(1.0, _Grid.x);
            float bw = max(.01, _Envelope.y / bays), th = max(.01, _Grid.w);
            // Break lines wobble so clipped cell edges read as jagged concrete instead of ruler cuts.
            float wobS = ((rough(a * 1.05) - .5) * 1.15 + (rough(a * 3.4) - .5) * .36) * .44;
            float wobY = ((rough(a * .93 + float2(19.1, 7.3)) - .5) * 1.15 + (rough(a * 3.3 + float2(5.9, 13.7)) - .5) * .36) * .44;
            float s = dot(p, _Axis.xyz);
            float2 cu = float2((s + wobS - _Envelope.x) / bw, (p.y + wobY - _Grid.z) / th);
            float2 cid = clamp(floor(cu), 0.0, float2(bays - 1.0, tiers - 1.0));
            float dead = DeadBit(cid.y * bays + cid.x);
            float2 fr = clamp(cu - cid, 0.0, 1.0);
            float band = 0.0;
            if (dead < .5)
            {
                // Ceiling edge: the tier directly above this cell has fallen.
                if (cid.y + 1.0 < tiers && DeadBit((cid.y + 1.0) * bays + cid.x) > .5)
                    band = max(band, 1.0 - smoothstep(.12, 1.0, (1.0 - fr.y) * th + (rough(a * 2.7 + 3.3) - .5) * .42));
                // Side edges: the same tier of the neighbouring bay has fallen.
                if (cid.x > .5 && DeadBit(cid.y * bays + cid.x - 1.0) > .5)
                    band = max(band, 1.0 - smoothstep(.08, .96, fr.x * bw + (rough(a * 2.1 + 8.4) - .5) * .42));
                if (cid.x < bays - 1.5 && DeadBit(cid.y * bays + cid.x + 1.0) > .5)
                    band = max(band, 1.0 - smoothstep(.08, .96, (1.0 - fr.x) * bw + (rough(a * 2.4 + 4.6) - .5) * .42));
            }
            return float2(dead, band);
        }
        // Exposed slab / crushed aggregate palette shared by every fresh break line.
        half3 SlabTone(float2 a)
        {
            float grit = saturate(rough(a * 7.1) * .55 + rough(a * 23.0) * .45);
            return lerp(half3(.39,.355,.31), half3(.15,.135,.12), grit * .8);
        }
        float3 Fracture(Varyings i)
        {
            float3 p = i.rest;
            float2 a = float2(p.x + p.z * .91, p.y + p.x*.28 - p.z*.39);
            if (_Cut.y > .5)
            {
                // The standing shell keeps everything under the break; the fallen chunk keeps
                // everything above it. Both share the same jagged line in rest space.
                float cutJag = ((rough(a * 1.05) - .5) * 1.15 + (rough(a * 3.4) - .5) * .36) * _Cut.w;
                float cutEdge = _Cut.x + cutJag;
                if (_Cut.y < 1.5) clip(cutEdge - p.y);
                else
                {
                    clip(p.y - cutEdge);
                    // A later collapse only animates storeys that were still standing: nothing
                    // above the earlier break line (_Axis.w) comes back for a second fall.
                    clip(_Axis.w + cutJag - p.y);
                }
            }
            if (_Slice.y > .5)
            {
                float s = dot(p, _Axis.xyz);
                // A grid chunk belongs to one bay strip: trim it inward at the strip edges (small
                // jag, never outward so it cannot overlap a standing neighbouring bay). A one-cell
                // building writes a zero _Span and keeps the whole building width as before.
                if (_Span.y > _Span.x + .001)
                {
                    float stripJag = max(0.0, rough(a * 1.05) - .32) * .6;
                    clip(s - _Span.x - stripJag);
                    clip(_Span.y - s - stripJag);
                }
                float groundY = _Cut.y > 1.5 ? _Cut.z : _Envelope.z;
                clip(i.world.y - groundY + .08);
                float jag = (rough(a * .64)-.5)*1.64 + (rough(a * 3.81)-.5)*.43;
                float cell = saturate((s - _Envelope.x + jag) / _Envelope.y) * _Slice.y;
                clip(.49999 - abs(min(cell, _Slice.y - .001) - (_Slice.x + .5)) - i.progressFog.x * .018);
            }
            if (StandingGrid())
            {
                // A standing shell drops every fragment that belongs to an already collapsed cell.
                float2 sc = StandingCell(p, a);
                clip(.5 - sc.x);
            }
            float m0 = metric(p, _StrikeA), m1 = metric(p, _StrikeB), m2 = metric(p, _StrikeC);
            float m3 = metric(p, _StrikeD), m4 = metric(p, _StrikeE), m5 = metric(p, _StrikeF);
            float d2 = min(min(m0, m1), min(m2, min(m3, min(m4, m5))));
            if (d2 > 8.5) return float3(3,0,.5);
            float3 strike = m0 == d2 ? _StrikeA.xyz : (m1 == d2 ? _StrikeB.xyz :
                (m2 == d2 ? _StrikeC.xyz : (m3 == d2 ? _StrikeD.xyz : (m4 == d2 ? _StrikeE.xyz : _StrikeF.xyz))));
            float3 offset = p - strike;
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
                // Exposed slab and crushed aggregate along a partial collapse break line.
                if (_Cut.y > .5)
                {
                    float2 ca = float2(i.rest.x + i.rest.z * .91, i.rest.y + i.rest.x*.28 - i.rest.z*.39);
                    float slabJag = ((rough(ca * 1.05) - .5) * 1.15 + (rough(ca * 3.4) - .5) * .36) * _Cut.w;
                    float dy = _Cut.y < 1.5 ? (_Cut.x + slabJag - i.rest.y) : (i.rest.y - _Cut.x - slabJag);
                    float cutBand = 1 - smoothstep(0, 1.05, max(dy, 0));
                    half3 slab = SlabTone(ca);
                    slab *= .58 + .42 * smoothstep(0, .32, max(dy, 0));
                    float ribX = 1 - smoothstep(.018, .075, abs(frac(ca.x * .72 + rough(ca * 2.1) * .06) - .5));
                    float ribY = 1 - smoothstep(.018, .075, abs(frac(ca.y * .61 + rough(ca * 2.8) * .06) - .5));
                    float rebar = saturate(max(ribX, ribY)) * (1 - smoothstep(.16, .72, abs(dy)));
                    half3 steel = lerp(half3(.075,.085,.080), half3(.30,.17,.095), rough(ca * 11.7));
                    albedo = lerp(albedo, slab, cutBand * .94);
                    albedo = lerp(albedo, steel, rebar * cutBand * .52);
                }
                // 2D grid: standing cells beside a collapsed tier / bay expose their slab edge.
                if (StandingGrid())
                {
                    float2 ca = float2(i.rest.x + i.rest.z * .91, i.rest.y + i.rest.x*.28 - i.rest.z*.39);
                    float band = StandingCell(i.rest, ca).y;
                    half3 slab = SlabTone(ca) * (.62 + .38 * (1 - band));
                    float edgeRib = 1 - smoothstep(.018, .075, abs(frac(ca.x * .68 + rough(ca * 2.4) * .05) - .5));
                    albedo = lerp(albedo, slab, band * .94);
                    albedo = lerp(albedo, half3(.11,.105,.09), edgeRib * band * .24);
                }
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
