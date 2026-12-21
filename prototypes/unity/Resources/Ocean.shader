Shader "Skifia/Ocean"
{
    Properties
    {
        _Dawn ("Sky radiance", 2D) = "gray" {}
        _CloudDrift ("Cloud drift", Vector) = (0,0,0,0)
        _WaveNoise ("Ripples", 2D) = "gray" {}
        _Bathymetry ("Seabed elevation bytes", 2D) = "black" {}
        _Grid ("Cells per metre, last vertex and height offset", Vector) = (1, 1, 0, 0)
        _SunDirection ("Sun direction", Vector) = (0, 1, 0, 0)
        _Submerged ("Underwater", Float) = 0
        _Seconds ("Simulation seconds", Float) = 0
        _WeatherPhase ("Day, dusk, storm and moon", Vector) = (0, 0, 0, 0)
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

            #include "Sunlight.hlsl"
            TEXTURE2D(_Dawn);
            SAMPLER(sampler_Dawn);
            TEXTURE2D(_Bathymetry);
            TEXTURE2D(_WaveNoise);
            SAMPLER(sampler_WaveNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float4 _CloudDrift;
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

            // Bend each wave front with a slower cross-swell. Its horizontal
            // derivative also turns the reflected light around the curved crest.
            float3 Swell(float2 p, float2 k, float amplitude, float speed)
            {
                float2 across = float2(-k.y, k.x) * 0.41;
                float bend = dot(p, across) + speed * (0.37 * _Seconds);
                float phase = dot(p, k) - speed * _Seconds + 0.81 * sin(bend);
                float2 gradient = k + 0.81 * cos(bend) * across;
                float s = sin(phase);
                return amplitude * float3(s + 0.16 * (s * s - 0.5), gradient * cos(phase) * (1.0 + 0.32 * s));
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

            float Swash(float2 p, float depth_m, float distanceM, float footprint,
                        float4 wind, float4 chop, float4 drift)
            {
                // Rotate the finest spray through the backwash. Explicit, unwarped
                // gradients keep this extra tap mip-filtered and local to the beach.
                float2 sheet = float2(1.23 * p.x - 1.09 * p.y, 1.09 * p.x + 1.23 * p.y);
                float2 dx = ddx(sheet), dy = ddy(sheet);
                float spray = 0.5;
                UNITY_BRANCH
                if (distanceM < 19.0 && depth_m < 0.95)
                {
                    float2 flow = wind.xy * 1.8 + chop.xy * 0.51 + _Seconds * float2(0.18, -0.13);
                    float flecks = SAMPLE_TEXTURE2D_GRAD(_WaveNoise, sampler_WaveNoise, sheet + flow, dx, dy).a;
                    spray = lerp(flecks, 0.5, smoothstep(7.0, 19.0, distanceM));
                }

                // A broken crest moves toward decreasing depth. Uneven run-up
                // around pockets of clear water dissolves to a thin backwash.
                float beach = depth_m + 0.19 * (wind.z - 0.5) + 0.09 * (wind.w - 0.5)
                    + 0.075 * (chop.z - 0.5);
                float phase = 1.64 * _Seconds + 5.3 * drift.z + 1.25 * wind.z;
                float runUp = 0.088 + 0.045 * sin(phase) + 0.038 * (drift.w - 0.5);
                float rim = 1.0 - smoothstep(0.006, 0.082 + footprint, abs(beach - runUp));
                float wash = 1.0 - smoothstep(0.035, 0.18 + runUp, beach);
                float crest = smoothstep(0.53, 0.98, sin(12.3 * beach + phase));
                crest *= (1.0 - smoothstep(0.14, 0.75, beach)) * smoothstep(0.24, 0.62, wind.z);
                float froth = saturate(wash * 0.39 + rim * 0.57 + crest * 0.63);
                float pockets = 0.25 * wind.w + 0.45 * chop.w + 0.30 * spray;
                float lace = smoothstep(0.41, 0.67, pockets + 0.39 * (froth - 0.48));
                float coverage = froth * (0.16 + 0.80 * lace) * (0.78 + 0.26 * spray);
                float detail = (1.0 - smoothstep(0.025, 0.13, footprint))
                    * (1.0 - smoothstep(24.0, 68.0, distanceM));
                float distant = (0.15 + 0.31 * drift.w) * (1.0 - smoothstep(0.025, 0.35, depth_m));
                return lerp(distant, coverage, detail);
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
                float2 chopUV = float2(-0.207 * p.x + 0.359 * p.y, 0.244 * p.x + 0.141 * p.y);
                float4 chop = Wavelet(chopUV + _Seconds * float2(0.051, -0.081) + wind.yx * 0.34);
                float grain = 1.0 - smoothstep(9.0, 57.0, distanceM);
                float2 bands = float2(0.88 * wind.x - 0.77 * wind.y, 0.41 * wind.x + 1.62 * wind.y);
                float2 crossChop = float2(-0.50 * chop.x + 0.59 * chop.y, 0.87 * chop.x + 0.34 * chop.y);
                float2 ripples = drift.xy * 0.92 + bands + crossChop * (0.96 * grain);
                float2 slope = input.slope + ripples * (0.58 + 0.86 * drift.z + 0.56 * storm);
                float3 normal = normalize(float3(-slope.x, 1.0, slope.y));
                float3 view = offset / max(distanceM, 0.0001);
                float incidence = saturate(dot(view, normal) * (1.0 - 2.0 * _Submerged));
                float moon = _WeatherPhase.w;
                float farWeight = DistantSeaWeight(distanceM, view.y, _Submerged);
                float3 distant = 0.0;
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
                    float foam = Swash(p, depth, distanceM, footprint, wind, chop, drift);
                    float fresnel = 0.0204 + 0.9796 * pow(1.0 - incidence, 5.0);
                    float3 reflected = reflect(-view, normal);
                    reflected.y = abs(reflected.y);
                    float3 flatRay = float3(-view.x, abs(view.y), -view.z);
                    reflected = normalize(lerp(reflected, flatRay, farWeight));
                    float blur = smoothstep(14.0, 210.0, distanceM);
                    float2 skyUV = LightCoordinates(reflected, _SunDirection.xyz, _CloudDrift.xy, moon);
                    float mip = lerp(2.3 + 2.8 * blur + storm, 0.7 + 4.0 * smoothstep(0.0, 0.016, view.y), farWeight);
                    float3 field = SAMPLE_TEXTURE2D_LOD(_Dawn, sampler_Dawn, skyUV, mip).rgb;
                    float3 light = SkyRadiance(field, reflected, _SunDirection.xyz, _WeatherPhase.xyz, unity_FogColor.rgb, moon);
                    distant = DistantSea(-view, _SunDirection.xyz, _WeatherPhase.xyz, unity_FogColor.rgb, light, moon);
                    float alignment = saturate(dot(reflected, _SunDirection.xyz));
                    float radius = DiscRadius(_SunDirection.xyz, _WeatherPhase.xyz, moon);
                    float glint = pow(alignment, lerp(720.0, 115.0, blur) / (1.0 + 180.0 * radius * radius));
                    float3 tint = moon != 0.0 ? MoonColour(moon) * 0.36 : SunColour(_WeatherPhase.xyz);
                    light += tint * (glint * (4.7 - 3.91 * blur) + 0.14 * pow(alignment, 46.0)) * (1.0 - storm);
                    float whitecaps = smoothstep(0.67, 0.835, drift.z + 0.32 * (wind.z - 0.5))
                        * (0.079 + 0.57 * storm) * (0.41 + 0.59 * wind.w);
                    foam = max(foam, whitecaps);
                    // Straight alpha approximates transmission to the visible terrain.
                    // Normalise the surface contributions so the blend applies alpha once.
                    float scatter = 1.0 - exp(-0.71 * optical);
                    alpha = lerp(lerp(scatter, 1.0, fresnel), 1.0, foam);
                    float ambient = 1.0 - 0.89 * abs(moon);
                    water = lerp(scatter * ambient * ScatterLight(optical, drift.z, storm), light, fresnel);
                    water = lerp(water, float3(0.82, 0.862, 0.81) * ambient, foam) / max(alpha, 0.001);
                    alpha *= contact;
                }
                water *= 1.0 - 0.16 * _WeatherPhase.y - 0.22 * storm;
                float transmission = exp(-distanceM * unity_FogParams.y * 0.69314718);
                float3 colour = lerp(unity_FogColor.rgb, water, transmission);
                return half4(lerp(colour, distant, farWeight), alpha);
            }
            ENDHLSL
        }
    }
}
