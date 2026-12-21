Shader "Skifia/Dawn"
{
    Properties
    {
        _Dawn ("Sky radiance", 2D) = "gray" {}
        _CloudDrift ("Cloud drift", Vector) = (0,0,0,0)
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _WeatherPhase ("Day, dusk, storm and moon", Vector) = (0, 0, 0, 0)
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
                float moon = _WeatherPhase.w;
                float3 above = float3(ray.x, abs(ray.y), ray.z);
                float2 uv = LightCoordinates(above, sun, _CloudDrift.xy, moon);
                // Beyond the ocean mesh, blur the reflection with the existing
                // mip chain. Preserve the full cloud detail right to the skyline.
                float roughness = 4.0 * smoothstep(0.0, 0.016, -ray.y);
                float3 field = SAMPLE_TEXTURE2D_BIAS(_Dawn, sampler_Dawn, uv, roughness).rgb;
                float3 air = SkyRadiance(field, above, sun, _WeatherPhase.xyz, unity_FogColor.rgb, moon);
                float3 disc = CelestialDisc(ray, sun, _WeatherPhase.xyz, moon, fwidth(length(ray - sun)));
                float3 sea = DistantSea(ray, sun, _WeatherPhase.xyz, unity_FogColor.rgb, air, moon);
                float3 sky = ray.y < 0.0 ? sea : air + disc;
                return half4(lerp(sky, unity_FogColor.rgb, _Submerged), 1.0);
            }
            ENDHLSL
        }
    }
}
