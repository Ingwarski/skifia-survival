Shader "Skifia/Ground"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Seeded grain", 2D) = "gray" {}
        [NoScaleOffset] _Slopes ("Shared XZ normals", 2D) = "gray" {}
        [NoScaleOffset] _MeadowTex ("Meadow albedo", 2D) = "gray" {}
        [NoScaleOffset] _StoneTex ("Cliff albedo", 2D) = "gray" {}
        [NoScaleOffset] _SandTex ("Beach albedo", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Ground"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroundVertex
            #pragma fragment GroundFragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            TEXTURE2D(_Slopes);
            SAMPLER(sampler_Slopes);
            TEXTURE2D(_MeadowTex);
            SAMPLER(sampler_MeadowTex);
            TEXTURE2D(_StoneTex);
            SAMPLER(sampler_StoneTex);
            TEXTURE2D(_SandTex);
            SAMPLER(sampler_SandTex);

            // Decoded photos start at the bottom in Unity and the top in Godot.
            // Reverse V on photos only. The generated maps use raw byte rows.
            float2 PhotoUV(float2 uv)
            {
                return float2(uv.x, -uv.y);
            }

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 layers : TEXCOORD2;
                half2 extras : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings GroundVertex(float3 positionOS : POSITION, float3 normalOS : NORMAL,
                                  half4 layers : COLOR, half2 extras : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.layers = layers;
                o.extras = extras;
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            // Smooth the bump gradient while keeping the original footprint for mip selection.
            float Grain(float2 q)
            {
                float2 f = frac(q - 0.5);
                float2 eased = q + f * (1.0 - f) * (2.0 * f - 1.0);
                return SAMPLE_TEXTURE2D_GRAD(_Grain, sampler_Grain, eased / 256.0,
                    ddx(q) / 256.0, ddy(q) / 256.0).r - 0.5;
            }

            float2 Slope(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_Slopes, sampler_Slopes, uv, 0).rg;
            }

            // Cubic B-spline from four bilinear taps. The mountain shading is independent
            // of triangle diagonals, including where adjacent tile meshes meet.
            float3 Hillside(float2 eastSouth)
            {
                float2 grid = eastSouth * (512.0 / 1500.0);
                float2 f = frac(grid);
                float2 g = 1.0 - f;
                float2 a = g*g*g / 6.0;
                float2 b = (4.0 - 6.0*f*f + 3.0*f*f*f) / 6.0;
                float2 d = f*f*f / 6.0;
                float2 low = a + b;
                float2 high = 1.0 - low;
                float2 l = (floor(grid) - 0.5 + b / low) / 513.0;
                float2 r = (floor(grid) + 1.5 + d / high) / 513.0;
                float2 north = lerp(Slope(l), Slope(float2(r.x, l.y)), high.x);
                float2 south = lerp(Slope(float2(l.x, r.y)), Slope(r), high.x);
                float2 side = 2.0 * lerp(north, south, high.y) - 1.0;
                return float3(side.x, sqrt(saturate(1.0 - dot(side, side))), side.y);
            }

            half4 GroundFragment(Varyings i) : SV_Target
            {
                float2 p = float2(i.world.x, -i.world.z);
                float h = i.world.y;
                float depth = -TransformWorldToView(i.world).z;
                float3 n = normalize(i.normal);
                if (h > 38.0)
                    n = normalize(lerp(n, Hillside(p), smoothstep(38.0, 58.0, h)));
                float steepness = 1.0 - n.y;
                float2 q = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                float region = Grain(q * 0.026);
                // Warp the meadow at two scales to break up rows in the noise lattice.
                float2 skew = float2(0.94 * p.x + 0.34 * p.y, -0.34 * p.x + 0.94 * p.y);
                float mottle = Grain(skew * 0.17 + float2(2.5, -1.7) * region);
                float clump = Grain(q * 0.87 + float2(1.3 * mottle, 2.7 * region - mottle));
                float weathering = Grain(float2(q.x + h * 0.64, q.y - h * 0.48) * 0.42 + float2(mottle, clump) * 0.55);
                float outcrop = Grain(float2(skew.y + h * 0.7, h - skew.x * 0.82) * 1.07 + 0.84 * weathering);
                // Warp in metres before projecting so adjacent tiles share the same
                // photograph, even at the seam between a cliff and its horizontal cap.
                float2 warp = float2(mottle, region) * 1.6 + float2(region, mottle) * float2(2.1, -1.4);
                float3 crag = float3(p.x + warp.x, -h + region * 2.7 + weathering * 0.42, p.y + warp.y) / 4.2;
                float3 weights = n * n;
                weights *= weights;
                weights /= dot(weights, float3(1.0, 1.0, 1.0));
                half3 cliff = SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, PhotoUV(crag.zy)).rgb * weights.x
                    + SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, PhotoUV(crag.xz)).rgb * weights.y
                    + SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, PhotoUV(crag.xy)).rgb * weights.z;
                half3 meadow = SAMPLE_TEXTURE2D(_MeadowTex, sampler_MeadowTex, PhotoUV((q + warp * 0.68) / 2.0)).rgb;
                half3 beach = SAMPLE_TEXTURE2D(_SandTex, sampler_SandTex, PhotoUV((skew + warp) / 7.5)).rgb;
                // Normalise by the linear RGB means of the three diffuse maps. This keeps
                // the seasonal colours while retaining the local colour of leaves and grit.
                cliff *= half3(4.31, 6.87, 11.95);
                meadow *= half3(3.15, 4.27, 9.51);
                beach *= half3(4.41, 5.77, 9.12);
                float detail = 1.0 - smoothstep(18.0, 84.0, depth);
                float chips = 0.55 * outcrop + 0.45 * clump;
                float grit = Grain(q * 16.0 + warp * 0.85 + float2(chips, clump) * 0.7);

                // Shade the biome boundaries at multiple scales. The source IDs stay discrete.
                float variation = 0.42 * mottle + 0.36 * clump + 0.22 * chips;
                float4 mask = i.layers + i.layers * (1.0 - i.layers) * variation * float4(1.9,-1.9,1.9,-1.9);
                float dry = i.extras.x + i.extras.x * (1.0 - i.extras.x) * variation * 1.9;
                float drift = weathering * 0.36 + clump * 0.16 + mottle * 0.39 + outcrop * 0.09;
                float rock = max(mask.b, smoothstep(0.03, 0.38, steepness + variation * 0.19));
                float alpine = smoothstep(70.0, 96.0, h + 7.0 * mask.a + 16.0 * drift);
                float snow = alpine * (1.0 - smoothstep(0.025, 0.48, steepness + drift * 0.72));
                float sand = mask.r;
                float wet = sand * (1.0 - smoothstep(-0.2, 0.7, h + 0.18 * clump + 0.06 * chips));

                float growth = saturate(0.48 + region + mottle * 0.65 - clump * 0.45);
                half3 land = lerp(half3(0.074,0.128,0.037), half3(0.217,0.210,0.068), growth);
                land = lerp(land, lerp(half3(0.059,0.086,0.030), half3(0.135,0.089,0.043), growth), mask.g);
                land = lerp(land, lerp(half3(0.193,0.149,0.046), half3(0.397,0.276,0.126), growth), dry);
                land *= lerp(half3(1.0,1.0,1.0), meadow, detail) * (1.0 + clump * 0.26 + grit * 0.17);

                // Rust-coloured seams dip beneath the snow. Fade fissures in the distance.
                float fault = smoothstep(0.03, 0.44, outcrop - 0.43 * weathering + 0.16 * chips);
                half3 stone = lerp(half3(0.130,0.140,0.153), half3(0.251,0.198,0.151),
                    saturate(0.40 - region + 0.65 * mottle + weathering));
                // Broken fracture lines, without regularly spaced bands around the ridge.
                float seam = weathering + 0.54 * outcrop - 0.27 * mottle + 0.18 * chips;
                float fissure = 1.0 - smoothstep(0.012, 0.078, abs(seam));
                fissure *= smoothstep(0.12, 0.42, steepness) * (1.0 - smoothstep(25.0, 96.0, depth));
                // Keep a faint rock pattern on the distant ridge after the grass fades.
                stone *= lerp(half3(1.0,1.0,1.0), cliff, 0.22 + 0.78 * detail) * (0.98 - 0.15 * fault + 0.24 * weathering
                    + 0.18 * chips + 0.12 * grit - 0.16 * fissure);
                land = lerp(land, stone, rock);
                float wind = smoothstep(-0.21, 0.24, clump - 0.54 * weathering + 0.27 * chips);
                half3 frost = lerp(float3(0.32, 0.395, 0.49), float3(0.54, 0.585, 0.62), wind);
                frost *= 1.0 + chips * 0.16 + grit * 0.075;
                land = lerp(land, frost, snow);

                float ripple = cos(dot(q, float2(18.0,8.0)) + 7.4 * clump + 1.1 * chips)
                             * (1.0 - smoothstep(12.0, 46.0, depth * 3.1));
                float shingle = smoothstep(0.15, 0.45, grit - 0.24 * chips);
                half3 tide = half3(0.405,0.316,0.207) * lerp(half3(1.0,1.0,1.0), beach, detail);
                tide *= 1.0 + ripple * 0.037 + chips * 0.14 + grit * 0.12;
                tide = lerp(tide, stone, shingle * (0.41 + 0.45 * clump));
                tide = lerp(tide, half3(0.081,0.106,0.084), i.extras.y);
                land = lerp(land, tide, sand);

                // Millimetre grain affects the normal only at resolvable distances.
                float fine = 1.0 - smoothstep(2.0, 9.0, depth);
                float relief = lerp(0.018 * chips + fine * 0.005 * grit,
                    0.021 * chips + 0.036 * weathering - 0.009 * fault, rock) - fissure * 0.024;
                relief = lerp(relief, 0.029 * wind + 0.006 * chips + fine * 0.0012 * grit, snow);
                relief = lerp(relief, 0.0016 * ripple + fine * (0.0012 * shingle + 0.0016 * grit), sand);
                // Restrict the luminance-derived relief to readable close-up detail.
                // The snow layer buries the cracks and litter beneath it.
                half3 surfaceDetail = lerp(lerp(meadow, cliff, rock), beach, sand);
                float micro = clamp(dot(surfaceDetail, float3(0.213, 0.715, 0.072)) - 1.0, -0.8, 0.8);
                relief += fine * micro * lerp(lerp(0.002, 0.008, rock) * (1.0 - snow), 0.004, sand);
                float3 dx = ddx(i.world), dy = ddy(i.world);
                // Fade subpixel normal detail on grazing views while retaining broad colour.
                float resolved = 1.0 - smoothstep(0.004, 0.09, max(dot(dx, dx), dot(dy, dy)));
                float3 tx = cross(dy, n), ty = cross(n, dx);
                float area = dot(dx, tx);
                float3 gradient = tx * ddx(relief) + ty * ddy(relief);
                n = normalize(n * max(abs(area), 1e-9) - resolved * gradient * sign(area));

                float exposed = smoothstep(-0.11, 0.12, h);
                float reflection = exposed * (0.22 + 0.16 * wet);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(land * (1.0 + region * 0.19 + mottle * 0.22 - wet * 0.49));
                surface.specular = 0.16 * reflection * reflection;
                surface.smoothness = 1.0 - clamp(0.91 - 0.11 * rock - 0.07 * snow - 0.42 * wet * exposed + chips * 0.07, 0.4, 1.0);
                surface.occlusion = 1;
                surface.alpha = 1;

                InputData lighting = (InputData)0;
                lighting.positionWS = i.world;
                lighting.normalWS = n;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                lighting.shadowCoord = TransformWorldToShadowCoord(i.world);
                lighting.bakedGI = EvaluateAmbientProbeSRGB(n);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                half4 result = UniversalFragmentPBR(lighting, surface);
                return half4(MixFog(result.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        // The opaque surface has no cutouts or vertex displacement. Depth and directional
        // shadows need only the original grid, without any of the material sampling.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 ShadowVertex(float3 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 world = ApplyShadowBias(TransformObjectToWorld(positionOS),
                    TransformObjectToWorldNormal(normalOS), _LightDirection);
                return ApplyShadowClamping(TransformWorldToHClip(world));
            }
            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DepthVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }
            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
