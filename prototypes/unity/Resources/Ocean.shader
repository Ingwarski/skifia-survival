Shader "Skifia/Ocean"
{
    Properties
    {
        _Dawn ("Cloud deck", Cube) = "" {}
        _WaveNoise ("Ripples", 2D) = "gray" {}
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _Seconds ("Simulation seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURECUBE(_Dawn);
            SAMPLER(sampler_Dawn);
            TEXTURE2D(_WaveNoise);
            SAMPLER(sampler_WaveNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float _Submerged;
                float _Seconds;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surface : TEXCOORD0;
                float2 slope : TEXCOORD1;
            };

            // Height and both horizontal derivatives in the original east/south frame.
            float3 Swell(float2 p, float2 k, float amplitude, float speed)
            {
                float phase = dot(p, k) - speed * _Seconds;
                return amplitude * float3(sin(phase), k * cos(phase));
            }

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(positionOS);
                float2 p = float2(world.x, -world.z);
                float3 wave = Swell(p, float2(0.21, -0.39), 0.075, 2.08)
                            + Swell(p, float2(0.94, -0.41), 0.033, 3.17)
                            + Swell(p, float2(-0.58, -1.65), 0.013, 4.14);
                world.y = wave.x * (1.0 - smoothstep(7.0, 40.0, length(positionOS.xz)));
                output.slope = wave.yz;
                output.surface = world;
                output.positionCS = TransformWorldToHClip(world);
                return output;
            }

            float3 Wavelet(float2 uv)
            {
                float3 sampleData = SAMPLE_TEXTURE2D(_WaveNoise, sampler_WaveNoise, uv).rgb;
                return float3((sampleData.xy - 0.5) * 0.5, sampleData.z);
            }

            float Foam(float2 p, float depth, float distanceM, float wind, float chop, float footprint)
            {
                float2 driftUV = float2(0.018 * p.x - 0.013 * p.y, 0.013 * p.x + 0.018 * p.y);
                float drift = Wavelet(driftUV + _Seconds * float2(0.008, -0.013)).z;
                float wash = 0.135 + 0.065 * sin(1.42 * _Seconds + 5.0 * drift);
                float beach = depth + 0.20 * (wind - 0.5) + 0.075 * (chop - 0.5);
                float bubbles = smoothstep(0.29, 0.67, wind * 0.42 + chop * 0.58);
                float lace = 1.0 - smoothstep(0.01, wash + footprint, abs(beach - wash * 0.65));
                float breaker = sin(13.0 * beach + 2.1 * _Seconds + 4.0 * drift);
                float crest = smoothstep(0.20, 0.96, breaker) * (1.0 - smoothstep(0.16, 0.80, beach));
                // Merge distant breakers into a faint wash before they alias into dots.
                float detail = (1.0 - smoothstep(0.055, 0.22, footprint))
                             * (1.0 - smoothstep(18.0, 62.0, distanceM));
                return lerp(0.20 * (1.0 - smoothstep(0.0, 0.66, depth)),
                    max(lace * (0.38 + 0.57 * bubbles), crest * bubbles * (0.38 + 0.62 * drift)), detail);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = float2(input.surface.x, -input.surface.z);
                float3 wind = Wavelet(p * float2(0.104, 0.172) + _Seconds * float2(-0.034, 0.062));
                float3 chop = Wavelet(p.yx * float2(0.426, 0.349) + _Seconds * float2(0.051, -0.085));
                float2 slope = input.slope + 1.45 * wind.xy + 0.77 * chop.yx;
                float3 normal = normalize(float3(-slope.x, 1.0, slope.y));
                float3 offset = _WorldSpaceCameraPos - input.surface;
                float distanceM = length(offset);
                float3 view = offset / max(distanceM, 0.0001);
                float incidence = saturate(dot(view, normal) * (1.0 - 2.0 * _Submerged));
                float3 water;
                float alpha;
                if (_Submerged > 0.5)
                {
                    // Snell's window above a submerged viewer.
                    water = float3(0.025, 0.19, 0.21);
                    alpha = lerp(0.96, 0.32, smoothstep(0.62, 0.72, incidence));
                }
                else
                {
                    float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                    float raw = SampleSceneDepth(uv);
                    #if UNITY_REVERSED_Z
                        bool sky = raw <= 0.000001;
                    #else
                        bool sky = raw >= 0.999999;
                        raw = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                    #endif
                    float3 bottom = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                    float depth = sky ? 100.0 : max(0.0, input.surface.y - bottom.y);
                    float optical = length(bottom - input.surface);
                    float footprint = min(fwidth(depth), 0.32);
                    float contact = smoothstep(0.0, 0.035 + 1.35 * footprint, depth);
                    float foam = Foam(p, depth, distanceM, wind.z, chop.z, footprint);
                    float fresnel = pow(1.0 - incidence, 5.0);
                    float3 reflected = reflect(-view, normal);
                    float blur = smoothstep(14.0, 210.0, distanceM);
                    float3 light = SAMPLE_TEXTURECUBE_LOD(_Dawn, sampler_Dawn, reflected, 1.0 + 2.0 * blur).rgb;
                    float glint = pow(saturate(dot(reflected, _SunDirection.xyz)), lerp(420.0, 110.0, blur));
                    light += float3(1.0, 0.65, 0.34) * glint * (2.2 - 1.7 * blur);
                    water = lerp(float3(0.026, 0.24, 0.219), float3(0.004, 0.052, 0.104),
                        1.0 - exp(-0.155 * optical));
                    water = lerp(water, light, 0.06 + 0.94 * fresnel);
                    water = lerp(water, float3(0.63, 0.75, 0.74), foam);
                    alpha = contact * saturate(0.04 + 1.0 - exp(-0.29 * optical) + 0.82 * fresnel + foam);
                }
                float transmission = exp(-distanceM * lerp(0.00051, 0.12, _Submerged));
                return half4(lerp(unity_FogColor.rgb, water, transmission), alpha);
            }
            ENDHLSL
        }
    }
}
