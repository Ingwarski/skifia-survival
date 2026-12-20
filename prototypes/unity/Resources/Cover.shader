Shader "Skifia/Cover"
{
    Properties
    {
        [HideInInspector] _BreezeSeconds ("Island time", Float) = 0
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
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(CoverColors)
            UNITY_DEFINE_INSTANCED_PROP(float4, _CoverTint)
        UNITY_INSTANCING_BUFFER_END(CoverColors)

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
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
            float scale = 1 - smoothstep(14,23,distance(_WorldSpaceCameraPos.xz, origin.xz));
            float gust = 0;
            // Use one stable shape per plant, including petals and stems.
            if (v.color.a > 0.25)
            {
                float spread = frac(dot(origin.xz, float2(0.317,-0.739)));
                v.positionOS.xz *= lerp(0.83, 1.22, spread);
                v.positionOS.y *= lerp(1.12, 0.56, spread);
                float phase = dot(origin.xz,float2(0.53,-0.32)) + _BreezeSeconds * 1.82;
                gust = sin(phase) * (0.12 + 0.12 * spread);
            }
            o.world = TransformObjectToWorld(v.positionOS * scale);
            o.world += float3(1,0,-0.33) * gust * max(o.world.y - origin.y, 0);
            o.clipPos = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normalOS);
            o.color = half4(v.color.rgb * UNITY_ACCESS_INSTANCED_PROP(CoverColors,_CoverTint).rgb, v.color.a);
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
                half3 blade = i.color.rgb * (1 + half3(0.25,0.13,0.04) * ridge * closeLeaf);
                half3 pigment = i.color.a > 0.8 ? half3(0.93,0.63,0.11) : blade;
                half3 face = i.normal * IS_FRONT_VFACE(front, 1, -1);
                half3 n = normalize(lerp(half3(0,1,0), face, 0.42));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = dot(n, sun.direction);
                half transmittance = i.color.a > 0.25 ? 0.36 * saturate(-diffuse) : 0;
                half3 light = EvaluateAmbientProbeSRGB(n) + sun.color * (saturate(diffuse) + transmittance) * sun.shadowAttenuation;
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
