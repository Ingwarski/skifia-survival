Shader "Skifia/Grove"
{
    Properties
    {
        [HideInInspector] _BreezeSeconds ("Island time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _BreezeSeconds;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 model : TEXCOORD1;
            half3 normal : TEXCOORD2;
            half4 color : TEXCOORD3;
            float2 uv : TEXCOORD4;
            half fog : TEXCOORD5;
        };

        Varyings GroveVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o;
            float2 origin = TransformObjectToWorld(float3(0,0,0)).xz * float2(1,-1);
            o.model = v.positionOS * float3(1,1,-1);
            float2 seed = frac(origin * float2(0.1591, 0.4187));
            // Offset the vein field independently on each stone, preserving local height.
            if (v.color.a < 0.12) o.model.xz += 6.0 * seed;
            float3 pos = v.positionOS;
            if (v.color.a > 0.5)
            {
                float crown = frac(dot(origin, float2(0.2541,0.6181)));
                float radius = length(pos.xz);
                pos.xz *= lerp(0.81, 1.16, crown);
                pos.y += (0.5 - crown) * radius * 0.40 + dot(o.model.xz, seed - 0.5) * 0.29;
                float3 world = TransformObjectToWorld(pos);
                float phase = dot(world.xz, float2(0.34,-0.21)) + _BreezeSeconds * 1.4;
                float gust = sin(phase) + 0.29 * sin(phase * 2.56 + world.y * 1.6);
                o.world = world + float3(1,0.18,-0.35) * (smoothstep(0.14,2.45,radius) * 0.068 * gust);
            }
            else o.world = TransformObjectToWorld(pos);
            o.clipPos = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv;
            o.fog = ComputeFogFactor(o.clipPos.z);
            float tint = 0.5 + 0.5 * sin(dot(frac(origin / 64) * 64 - 32, float2(11.1,2.7)));
            o.color = half4(v.color.rgb * lerp(half3(0.68,0.76,0.96), half3(1,1,0.77), tint), v.color.a);
            return o;
        }

        float Speck(float2 cell)
        {
            float3 p = frac(cell.xyx * float3(0.1031,0.11369,0.13787));
            p += dot(p, p.yzx + 19.19);
            return frac((p.x + p.y) * p.z);
        }

        float Grain(float2 p)
        {
            float2 f = frac(p);
            f = f * f * (3 - 2 * f);
            float2 cell = floor(p);
            return lerp(lerp(Speck(cell), Speck(cell + float2(1,0)), f.x),
                        lerp(Speck(cell + float2(0,1)), Speck(cell + 1), f.x), f.y);
        }

        // Share wind and the needle silhouette across the color, depth and shadow passes.
        half3 Pigment(Varyings i)
        {
            float3 paint = i.color.rgb;
            float detail = 1 - smoothstep(12, 57, distance(_WorldSpaceCameraPos, i.world));
            float footprint = fwidth(i.uv.x) + 0.23 * fwidth(i.uv.y);
            if (detail <= 0) return paint;
            float2 p = i.model.xz + float2(0.51,-0.87) * i.model.y;
            if (i.color.a < 0.12)
            {
                float mineral = Grain(p * 3.9) - 0.5;
                float beds = i.model.y * 8 + i.model.x * 1.75 + 1.9 * mineral;
                float vein = Grain(float2(p.x * 3.7,beds)) - 0.5;
                float flecks = Grain(p * 57) - 0.5;
                float exposure = smoothstep(-0.1, 0.59, i.model.y);
                float ridge = abs(vein + 0.62 * mineral);
                float crack = 1 - smoothstep(0.006, 0.053, ridge);
                float quartz = smoothstep(0.36, 0.54, ridge + 0.14 * flecks);
                float wear = 0.53 * mineral + 0.28 * vein + 0.30 * flecks - 0.48 * crack;
                paint *= 1 + detail * (wear - 0.42 * (1 - exposure));
                paint += detail * quartz * float3(0.105, 0.091, 0.069);
                float lichen = smoothstep(0.13, 0.31, mineral + 0.38 * flecks - 0.10 * exposure);
                paint = lerp(paint, float3(0.101, 0.115, 0.043), lichen * detail * 0.81);
            }
            else if (i.color.a < 0.5)
            {
                float2 bark = float2(atan2(i.model.x,i.model.z) * 7, i.model.y * 1.82);
                bark.x += 1.65 * Grain(bark * 0.34);
                float flakes = Grain(bark * float2(3.4,5.6)) - 0.5;
                float plates = smoothstep(0.19,0.65,Grain(bark) + 0.34 * flakes);
                paint *= 1 + detail * (0.84 * plates + 0.57 * flakes - 0.55);
            }
            else
            {
                float shoulder = i.uv.y > 0 ? 0.37 : 0.59;
                float envelope = min(i.uv.x / shoulder, (1 - i.uv.x) / (1 - shoulder));
                float edge = abs(i.uv.y) / max(envelope, 0.001);
                float buds = Grain(p * 11) - 0.5;
                float stem = i.uv.x - abs(i.uv.y) * (0.16 + i.uv.x * 0.19);
                float clusters = 1 - abs(2 * frac(stem * 7.3 + shoulder + buds * 0.58) - 1);
                float needles = 0.5 - abs(2 * frac(stem * 33 + buds * 1.28) - 1);
                float fine = 1 - smoothstep(0.012,0.045,footprint);
                float outline = max(0.075, 0.15 + 0.94 * clusters + 0.19 * buds + 0.66 * fine * needles);
                clip(lerp(1.001, outline, detail) - edge);
                float twig = 1 - smoothstep(0,0.085,edge);
                paint *= 1 + detail * (0.56 * fine * needles + 0.76 * buds + 0.26 * edge);
                paint *= lerp(float3(0.79, 0.83, 0.93), float3(1.18, 1.12, 0.81), i.uv.x);
                paint = lerp(paint, float3(0.071,0.048,0.025), twig * detail * fine);
            }
            return paint;
        }

        half4 DepthFragment(Varyings i) : SV_Target
        {
            Pigment(i);
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "Grove"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroveVertex
            #pragma fragment GroveFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 GroveFragment(Varyings i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(i.normal) * IS_FRONT_VFACE(front, 1, -1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate(dot(n, sun.direction));
                half3 light = EvaluateAmbientProbeSRGB(n) + sun.color * diffuse * sun.shadowAttenuation;
                return half4(MixFog(Pigment(i) * light, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            float3 _LightDirection;
            Varyings ShadowVertex(Attributes v)
            {
                Varyings o = GroveVertex(v);
                float3 world = ApplyShadowBias(o.world, o.normal, _LightDirection);
                o.clipPos = ApplyShadowClamping(TransformWorldToHClip(world));
                return o;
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
            #pragma vertex GroveVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            ENDHLSL
        }
    }
}
