Shader "Skifia/Ocean"
{
    Properties
    {
        _Dawn ("Cloud deck", Cube) = "" {}
        _WaveNoise ("Ripples", 2D) = "gray" {}
        _Bathymetry ("Seabed elevation bytes", 2D) = "black" {}
        _Grid ("Cells per metre, last vertex and height offset", Vector) = (1, 1, 0, 0)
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

            TEXTURECUBE(_Dawn);
            SAMPLER(sampler_Dawn);
            TEXTURE2D(_Bathymetry);
            TEXTURE2D(_WaveNoise);
            SAMPLER(sampler_WaveNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float4 _WeatherPhase;
                float4 _Grid;
                float _Submerged;
                float _Seconds;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surface : TEXCOORD0;
                float2 slope : TEXCOORD1;
            };

            // SharedTerrain encodes little-endian, unsigned 1/256 m heights.
            float HeightAt(int2 ij)
            {
                float2 bytes = LOAD_TEXTURE2D(_Bathymetry, ij).rg;
                return _Grid.z + dot(bytes, float2(255.0 / 256.0, 255.0));
            }

            float Seabed(float2 p)
            {
                // Use the NE–SW diagonal of IslandLandscape, including on the last grid edge.
                float2 grid = clamp(p * _Grid.x, 0.0, _Grid.y);
                int2 cell = (int2)min(floor(grid), _Grid.y - 1.0);
                float2 uv = grid - (float2)cell;
                float diagonal = uv.x + uv.y - 1.0;
                int2 corner = diagonal > 0.0 ? int2(1, 1) : int2(0, 0);
                float2 weights = min(uv, 1.0 - uv.yx);
                return abs(diagonal) * HeightAt(cell + corner)
                    + weights.x * HeightAt(cell + int2(1, 0))
                    + weights.y * HeightAt(cell + int2(0, 1));
            }

            // A second harmonic narrows the crest. Match the derivatives to its profile.
            float3 Swell(float2 p, float2 k, float amplitude, float speed)
            {
                float phase = dot(p, k) - speed * _Seconds;
                float s = sin(phase);
                return amplitude * float3(s + 0.16 * (s * s - 0.5), k * cos(phase) * (1.0 + 0.32 * s));
            }

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(positionOS);
                float2 p = float2(world.x, -world.z);
                // Fade shorter wavelengths first as the camera-centred grid spreads out.
                float radius = length(positionOS.xz);
                float3 swell = Swell(p, float2(0.21, -0.39), 0.084, 2.08)
                             + Swell(p, float2(0.37, -0.17), 0.021, 2.00);
                float3 wave = swell * (1.0 - smoothstep(16.0, 48.0, radius))
                            + Swell(p, float2(0.94, -0.41), 0.035, 3.17) * (1.0 - smoothstep(8.0, 24.0, radius))
                            + Swell(p, float2(-0.58, -1.65), 0.014, 4.14) * (1.0 - smoothstep(4.0, 14.0, radius));
                wave *= 1.0 + 0.30 * _WeatherPhase.z;
                world.y = wave.x;
                output.slope = wave.yz;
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
                // Swash fans out over the sand. The broken breaker behind it travels
                // towards shallower water and leaves cellular flecks on the backwash.
                float beach = depth_m + 0.21 * (wind.z - 0.5) + 0.065 * (chop.z - 0.5);
                float runUp = 0.11 + 0.057 * sin(1.65 * _Seconds + 4.2 * drift);
                float rim = 1.0 - smoothstep(0.013, 0.071 + footprint, abs(beach - runUp));
                float wash = 1.0 - smoothstep(0.055, 0.26 + runUp, beach);
                float crest = smoothstep(0.56, 0.99, sin(12.0 * beach + 1.78 * _Seconds + 4.1 * drift));
                crest *= (1.0 - smoothstep(0.16, 0.83, beach)) * smoothstep(0.24, 0.59, wind.z);
                float froth = max(wash * 0.35 + rim * 0.65, crest * 0.82);
                float cells = saturate(0.68 * chop.w + 0.49 * wind.w + 0.54 * chop.z);
                float detail = (1.0 - smoothstep(0.048, 0.18, footprint))
                    * (1.0 - smoothstep(19.0, 56.0, distanceM));
                return lerp(0.40 * (1.0 - smoothstep(0.04, 0.42, depth_m)),
                    froth * (0.20 + 0.80 * cells), detail);
            }

            float3 ScatterLight(float optical, float drift, float storm)
            {
                // Warm light drops out first. Use the same slow offshore bands as the surface wind.
                float3 clear = lerp(float3(0.014, 0.192, 0.189), float3(0.079, 0.353, 0.286), drift);
                float3 deep = float3(0.003, 0.037, 0.077);
                float3 water = lerp(deep, clear, exp(-float3(0.41, 0.176, 0.125) * optical));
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
                float2 windUV = float2(0.089 * p.x + 0.042 * p.y, -0.074 * p.x + 0.159 * p.y);
                float4 wind = Wavelet(windUV + _Seconds * float2(-0.026, 0.066) + drift.xy * 0.51);
                float4 chop = Wavelet(p.yx * float2(0.415, 0.282) + _Seconds * float2(0.051, -0.081) + wind.yx * 0.34);
                float grain = 1.0 - smoothstep(9.0, 57.0, distanceM);
                float2 bands = float2(0.88 * wind.x - 0.77 * wind.y, 0.41 * wind.x + 1.62 * wind.y);
                float2 ripples = drift.xy * 0.92 + bands + chop.yx * (0.84 * grain);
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
                    float depth = max(0.0, input.surface.y - Seabed(p));
                    // Estimate the light path in water using the refracted view angle.
                    float optical = depth * rsqrt(0.4375 + 0.5625 * incidence * incidence);
                    float footprint = min(fwidth(depth), 0.32);
                    float contact = smoothstep(0.0, 0.022 + 0.73 * footprint, depth);
                    float foam = Swash(depth, distanceM, footprint, wind, chop, drift.z);
                    float fresnel = 0.0204 + 0.9796 * pow(1.0 - incidence, 5.0);
                    float3 reflected = reflect(-view, normal);
                    reflected.y = abs(reflected.y);
                    float blur = smoothstep(14.0, 210.0, distanceM);
                    float3 light = SAMPLE_TEXTURECUBE_LOD(_Dawn, sampler_Dawn, reflected, 0.5 + 2.0 * blur + storm).rgb;
                    light = lerp(light, light * float3(0.74, 0.93, 1.12), _WeatherPhase.x);
                    light = lerp(light, unity_FogColor.rgb, 0.84 * storm);
                    float alignment = saturate(dot(reflected, _SunDirection.xyz));
                    float glint = pow(alignment, lerp(720.0, 115.0, blur));
                    float3 tint = lerp(float3(1.0, 0.71, 0.43), float3(1.0, 0.94, 0.87), _WeatherPhase.x);
                    light += tint * (glint * (4.7 - 3.91 * blur) + 0.14 * pow(alignment, 46.0)) * (1.0 - storm);
                    float whitecaps = smoothstep(0.67, 0.835, drift.z + 0.32 * (wind.z - 0.5))
                        * (0.079 + 0.57 * storm) * (0.41 + 0.59 * wind.w);
                    foam = max(foam, whitecaps);
                    // Straight alpha approximates transmission to the visible terrain.
                    // Normalise the surface contributions so the blend applies alpha once.
                    float scatter = 1.0 - exp(-0.71 * optical);
                    alpha = lerp(lerp(scatter, 1.0, fresnel), 1.0, foam);
                    water = lerp(scatter * ScatterLight(optical, drift.z, storm), light, fresnel);
                    water = lerp(water, float3(0.82, 0.862, 0.81), foam) / max(alpha, 0.001);
                    alpha *= contact;
                }
                water *= 1.0 - 0.16 * _WeatherPhase.y - 0.22 * storm;
                float transmission = exp(-distanceM * unity_FogParams.y * 0.69314718);
                return half4(lerp(unity_FogColor.rgb, water, transmission), alpha);
            }
            ENDHLSL
        }
    }
}
