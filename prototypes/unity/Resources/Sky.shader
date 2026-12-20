Shader "Skifia/Dawn"
{
    Properties
    {
        _Dawn ("Cloud deck", Cube) = "" {}
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _Dusk ("Dusk", Float) = 0
        _Storm ("Storm", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background"
               "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_Dawn);
            SAMPLER(sampler_Dawn);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float _Submerged, _Dusk, _Storm;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.ray = positionOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float3 sky = SAMPLE_TEXTURECUBE(_Dawn, sampler_Dawn, ray).rgb;
                // Keep the visible disc sharp independently of the reflection resolution.
                float distanceToSun = length(ray - _SunDirection.xyz);
                float disc = 1.0 - smoothstep(0.0041, 0.0058, distanceToSun);
                float aureole = 0.00055 / (distanceToSun * distanceToSun + 0.00078);
                sky += float3(1.0, 0.71, 0.43) * (4.5 * disc + aureole);
                sky *= 1.0 - 0.16 * _Dusk - 0.22 * _Storm;
                float haze = lerp(0.025 + _Storm * 0.86, 0.90, _Submerged);
                return half4(lerp(sky, unity_FogColor.rgb, haze), 1.0);
            }
            ENDHLSL
        }
    }
}
