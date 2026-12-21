Shader "Skifia/Dawn"
{
    Properties
    {
        _Dawn ("Cloud deck", Cube) = "" {}
        _WaveNoise ("Wind detail", 2D) = "gray" {}
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _Seconds ("Simulation seconds", Float) = 0
        _Day ("Daylight", Float) = 0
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
            TEXTURE2D(_WaveNoise);
            SAMPLER(sampler_WaveNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float _Submerged, _Day, _Dusk, _Storm;
                float _Seconds;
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
                float4 deck = SAMPLE_TEXTURECUBE(_Dawn, sampler_Dawn, ray);
                float height = saturate(ray.y);
                float altitude = smoothstep(0.015, 0.19, height);
                float2 projected = ray.xz / (height + 0.061);
                // Shear thin high cloud across the sunlit banks. The animation clock
                // also drives the water and freezes with the rest of the simulation.
                float2 highUV = float2(0.078 * projected.x - 0.056 * projected.y,
                    0.122 * projected.x + 0.184 * projected.y);
                float3 wind = SAMPLE_TEXTURE2D(_WaveNoise, sampler_WaveNoise,
                    highUV - _Seconds * float2(0.00017, 0.00092)).xyz;
                float detail = SAMPLE_TEXTURE2D(_WaveNoise, sampler_WaveNoise,
                    projected * 0.64 + wind.xy * 0.28 - _Seconds * float2(0.0026, 0.0038)).z;
                float wisps = smoothstep(0.43, 0.77, wind.z + 0.18 * (detail - 0.5)) * altitude;
                float edge = 4.0 * deck.a * (1.0 - deck.a);
                float billows = (detail - 0.50) * 0.58 + (wind.z - 0.50) * 0.38;
                float3 sky = lerp(deck.rgb, float3(0.73, 0.765, 0.854), wisps * (1.0 - deck.a) * 0.30);
                sky *= 1.0 + (edge + 0.22 * deck.a) * billows;
                sky *= lerp(float3(1.0, 1.0, 1.0), float3(0.74, 0.93, 1.12), _Day * (1.0 - deck.a));
                sky *= lerp(float3(1.0, 1.0, 1.0), float3(1.09, 0.88, 0.87), _Dusk * (1.0 - height));

                // Keep the sun sharp independently of cubemap resolution and fade
                // its warm forward scatter into the cooler light of the storm.
                float distanceToSun = length(ray - _SunDirection.xyz);
                float softness = max(fwidth(distanceToSun) * 0.6, 0.00035);
                float disc = 1.0 - smoothstep(0.0048 - softness, 0.0048 + softness, distanceToSun);
                float aureole = 0.00064 / (distanceToSun * distanceToSun + 0.00064);
                float3 tint = lerp(float3(1.0, 0.71, 0.43), float3(1.0, 0.94, 0.87), _Day);
                sky += tint * (5.7 * disc + aureole) * (1.0 - _Storm);
                sky *= 1.0 - 0.13 * _Dusk;
                float3 cloudBase = unity_FogColor.rgb * (0.86 + 0.46 * wind.z - 0.35 * deck.a);
                sky = lerp(sky, cloudBase, 0.94 * _Storm);
                float haze = lerp(0.011 + _Storm * 0.42 * (1.0 - altitude), 0.92, _Submerged);
                return half4(lerp(sky, unity_FogColor.rgb, haze), 1.0);
            }
            ENDHLSL
        }
    }
}
