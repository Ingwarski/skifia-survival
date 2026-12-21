Shader "Skifia/Dawn"
{
    Properties
    {
        _Dawn ("Sky radiance", 2D) = "gray" {}
        _CloudDrift ("Cloud drift", Vector) = (0,0,0,0)
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _WeatherPhase ("Day, dusk and storm", Vector) = (0, 0, 0, 0)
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

            #include "Sunlight.hlsl"
            TEXTURE2D(_Dawn);
            SAMPLER(sampler_Dawn);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float4 _CloudDrift;
                float4 _WeatherPhase;
                float _Submerged;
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
                float3 sun = _SunDirection.xyz;
                float2 uv = SkyCoordinates(ray, sun, _CloudDrift.xy);
                float3 field = SAMPLE_TEXTURE2D(_Dawn, sampler_Dawn, uv).rgb;
                float3 air = SkyRadiance(field, ray, sun, _WeatherPhase.xyz, unity_FogColor.rgb);
                float3 disc = SunDisc(ray, sun, _WeatherPhase.xyz, fwidth(length(ray - sun)));
                // The camera can see past the far clip plane from a high ridge.
                // Carry distant sea haze to the horizon without mirroring clouds below it.
                float3 sea = DistantSea(ray, sun, _WeatherPhase.xyz, unity_FogColor.rgb);
                // Both sides end at HorizonHaze with zero vertical slope.
                float3 sky = ray.y < 0.0 ? sea : air + disc;
                return half4(lerp(sky, unity_FogColor.rgb, _Submerged), 1.0);
            }
            ENDHLSL
        }
    }
}
