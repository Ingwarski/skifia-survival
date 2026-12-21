Shader "Skifia/Cover"
{
    Properties
    {
        [HideInInspector] _BreezeSeconds ("Island time", Float) = 0
        [HideInInspector] _CoverRanges ("Near and far fade limits", Vector) = (12,23,0,0)
        [PerRendererData] _CoverTint ("Pigment", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _BreezeSeconds;
            float4 _CoverRanges;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(CoverColors)
            UNITY_DEFINE_INSTANCED_PROP(float4, _CoverTint)
        UNITY_INSTANCING_BUFFER_END(CoverColors)

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 layer : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half4 color : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        Varyings CoverVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o;
            float3 origin = TransformObjectToWorld(float3(0,0,0));
            float4 tint = UNITY_ACCESS_INSTANCED_PROP(CoverColors,_CoverTint);
            float range = lerp(_CoverRanges.y, _CoverRanges.x, v.layer.x);
            float dist = distance(_WorldSpaceCameraPos.xz, origin.xz);
            float fade = 1 - smoothstep(range * (0.49 + 0.24 * tint.w), range, dist);
            float gust = 0.0;
            half3 pigment = v.color.rgb * tint.rgb;
            // Tall grass and the shorter second layer sit in the same soil.
            // Lower tips first, then retire the remaining root geometry.
            v.positionOS.xz *= smoothstep(0.0,0.34,fade);
            v.positionOS.y *= fade;
            if (v.color.a > 0.25 && fade > 0.0)
            {
                v.positionOS.xz *= lerp(0.91, 1.13, tint.w);
                v.positionOS.y *= lerp(1.16, 0.78, tint.w);
                // Shared canopy motion plus a shorter ripple along each stem.
                float phase = dot(origin.xz, float2(0.34,-0.21)) + _BreezeSeconds * 1.4;
                float flutter = dot(v.positionOS.xz, float2(3.4,1.2)) + 4.7 * tint.w;
                float height = max(v.positionOS.y, 0.0);
                gust = (0.08 + 0.16 * sin(phase) + 0.072 * sin(phase * 2.56 + flutter))
                     * height * saturate(height * 2.55);
                // Soil contact occludes the base. Individual blade tips stay open to the sky.
                pigment *= lerp(0.60, 1.0, smoothstep(0.0,0.11,height));
                if (v.color.a > 0.8)
                {
                    half3 petals = tint.w < 0.24 ? half3(0.24,0.29,0.93)
                                  : (tint.w < 0.47 ? half3(1,0.72,0.16) : half3(1,1,1));
                    pigment = v.color.rgb * (v.color.a > 0.9 ? petals : half3(1,1,1));
                }
            }
            o.world = TransformObjectToWorld(v.positionOS);
            o.world += float3(1,0,-0.35) * gust;
            o.clipPos = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normalOS);
            o.color = half4(pigment, v.color.a);
            o.fog = ComputeFogFactor(o.clipPos.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Cover"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CoverVertex
            #pragma fragment CoverFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 CoverFragment(Varyings i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float ridge = 1 - smoothstep(0.008, 0.036, abs(i.color.a - 0.5));
                float closeLeaf = 1 - smoothstep(0.04, 0.16, fwidth(i.color.a));
                half3 pigment = i.color.rgb * (1 + half3(0.28,0.17,0.07) * ridge * closeLeaf);
                half3 face = i.normal * IS_FRONT_VFACE(front, 1, -1);
                half3 n = normalize(lerp(half3(0,1,0), face, 0.37));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate(0.12 + 0.88 * dot(n, sun.direction));
                half back = i.color.a > 0.25 ? saturate(-dot(face, sun.direction)) : 0;
                half3 scattering = half3(0.44,0.36,0.15) * back * back;
                half3 light = EvaluateAmbientProbeSRGB(n) + sun.color * (diffuse + scattering) * sun.shadowAttenuation;
                return half4(MixFog(pigment * light, i.fog), 1);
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
            #pragma vertex CoverVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
