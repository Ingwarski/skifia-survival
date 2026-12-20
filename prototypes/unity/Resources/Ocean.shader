Shader "Skifia/Ocean"
{
    Properties
    {
        _Dawn ("Cloud deck", Cube) = "" {}
        _WaveNoise ("Ripples", 2D) = "gray" {}
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _Seconds ("Simulation seconds", Float) = 0
        _WeatherPhase ("Day, dusk and storm", Vector) = (0, 0, 0, 0)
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
                float4 _WeatherPhase;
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
                output.slope = wave.yz * (1.0 - smoothstep(12.0, 63.0, length(positionOS.xz)));
                output.surface = world;
                output.positionCS = TransformWorldToHClip(world);
                return output;
            }

            float4 Wavelet(float2 uv)
            {
                float4 sample_data = SAMPLE_TEXTURE2D(_WaveNoise, sampler_WaveNoise, uv);
                return float4((sample_data.xy - (128.0 / 255.0)) * 0.25, sample_data.zw);
            }

            float Swash(float depth_m, float distanceM, float footprint, float4 wind, float4 chop, float drift)
            {
                // A wave front travels landward. Let its broken tail retreat on a slower cycle.
                float beach = depth_m + 0.23 * (wind.z - 0.5) + 0.092 * (chop.z - 0.5);
                float run_up = 0.112 + 0.063 * sin(1.53 * _Seconds + 4.2 * drift);
                float rim = 1.0 - smoothstep(0.012, 0.067 + footprint, abs(beach - run_up));
                float wash = 1.0 - smoothstep(0.03, 0.29 + run_up, beach);
                float flecks = smoothstep(0.33, 0.71, 0.48 * wind.z + 0.28 * chop.z + 0.24 * chop.w);
                float breaker = sin(14.0 * beach + 2.1 * _Seconds + 5.4 * drift);
                float crest = smoothstep(0.40, 0.98, breaker) * (1.0 - smoothstep(0.11, 0.77, beach));
                float froth = max(wash * 0.38 + rim * 0.62, crest * (0.28 + drift * 0.53));
                float detail = (1.0 - smoothstep(0.055, 0.22, footprint))
                    * (1.0 - smoothstep(18.0, 62.0, distanceM));
                return lerp(0.16 * (1.0 - smoothstep(0.0, 0.64, depth_m)),
                    froth * (0.23 + 0.77 * flecks), detail);
            }

            float3 ScatterLight(float optical, float drift, float storm)
            {
                // Warm light drops out first. Use the same slow offshore bands as the surface wind.
                float3 clear = lerp(float3(0.018, 0.166, 0.163), float3(0.061, 0.293, 0.245), drift);
                float3 deep = float3(0.005, 0.041, 0.081);
                float3 water = lerp(deep, clear, exp(-float3(0.48, 0.182, 0.145) * optical));
                return lerp(water, float3(0.031, 0.071, 0.089), 0.64 * storm);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = float2(input.surface.x, -input.surface.z);
                float3 offset = _WorldSpaceCameraPos - input.surface;
                float distanceM = length(offset);
                float storm = _WeatherPhase.z;
                float2 drift_uv = float2(0.018 * p.x - 0.013 * p.y, 0.013 * p.x + 0.018 * p.y);
                float4 drift = Wavelet(drift_uv + _Seconds * float2(0.008, -0.013));
                float4 wind = Wavelet(p * float2(0.089, 0.186) + _Seconds * float2(-0.029, 0.063) + drift.xy);
                float4 chop = Wavelet(p.yx * float2(0.415, 0.282) + _Seconds * float2(0.051, -0.081) + wind.yx * 0.43);
                float grain = 1.0 - smoothstep(9.0, 57.0, distanceM);
                float2 ripples = drift.xy * 0.79 + wind.xy * float2(1.06, 1.71) + chop.yx * (0.71 * grain);
                float2 slope = input.slope + ripples * (0.58 + 0.86 * drift.z + 0.56 * storm);
                float3 normal = normalize(float3(-slope.x, 1.0, slope.y));
                float3 view = offset / max(distanceM, 0.0001);
                float incidence = saturate(dot(view, normal) * (1.0 - 2.0 * _Submerged));
                float3 water;
                float alpha;
                if (_Submerged > 0.5)
                {
                    // Snell's window above a submerged viewer.
                    water = lerp(float3(0.009, 0.066, 0.093), float3(0.031, 0.215, 0.211), drift.z);
                    water += float3(0.009, 0.046, 0.052) * smoothstep(0.45, 0.71, incidence);
                    alpha = lerp(0.97, 0.28, smoothstep(0.62, 0.72, incidence));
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
                    float foam = Swash(depth, distanceM, footprint, wind, chop, drift.z);
                    float fresnel = pow(1.0 - incidence, 5.0);
                    float3 reflected = reflect(-view, normal);
                    float blur = smoothstep(14.0, 210.0, distanceM);
                    float3 light = SAMPLE_TEXTURECUBE_LOD(_Dawn, sampler_Dawn, reflected, 1.0 + 2.0 * blur + storm).rgb;
                    float alignment = saturate(dot(reflected, _SunDirection.xyz));
                    float glint = pow(alignment, lerp(720.0, 115.0, blur));
                    float3 tint = lerp(float3(1.0, 0.71, 0.43), float3(1.0, 0.94, 0.87), _WeatherPhase.x);
                    light += tint * (glint * (3.65 - 2.86 * blur) + 0.14 * pow(alignment, 46.0)) * (1.0 - storm);
                    water = lerp(ScatterLight(optical, drift.z, storm), light, 0.035 + 0.965 * fresnel);
                    water = lerp(water, float3(0.70, 0.775, 0.77), foam);
                    alpha = contact * saturate(0.025 + 1.0 - exp(-0.25 * optical) + 0.86 * fresnel + foam);
                }
                water *= 1.0 - 0.16 * _WeatherPhase.y - 0.22 * storm;
                float transmission = exp(-distanceM * unity_FogParams.y * 0.69314718);
                return half4(lerp(unity_FogColor.rgb, water, transmission), alpha);
            }
            ENDHLSL
        }
    }
}
