Shader "Skifia/Ground"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Fine slopes, cavity, grain", 2D) = "gray" {}
        [NoScaleOffset] _Slopes ("Shared XZ normals, exposure, shelter", 2D) = "gray" {}
        [NoScaleOffset] _Contacts ("Tree and stone contact", 2D) = "black" {}
        [NoScaleOffset] _MeadowTex ("Meadow albedo", 2D) = "gray" {}
        [NoScaleOffset] _StoneTex ("Cliff albedo", 2D) = "gray" {}
        [NoScaleOffset] _SandTex ("Beach albedo", 2D) = "gray" {}
        [NoScaleOffset] _SnowTex ("Snow slopes, granules and drift", 2D) = "gray" {}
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
            TEXTURE2D(_Contacts);
            SAMPLER(sampler_Contacts);
            TEXTURE2D(_MeadowTex);
            SAMPLER(sampler_MeadowTex);
            TEXTURE2D(_StoneTex);
            SAMPLER(sampler_StoneTex);
            TEXTURE2D(_SandTex);
            SAMPLER(sampler_SandTex);
            TEXTURE2D(_SnowTex);
            SAMPLER(sampler_SnowTex);

            // Decoded photos start at the bottom in Unity and the top in Godot.
            // Reverse V on photos only. The generated maps use raw byte rows.
            float2 PhotoUV(float2 uv)
            {
                return float2(uv.x, -uv.y);
            }

            // Each lattice point owns a stable crop and one of three rotations 120°
            // apart. All triangles around that point see the same crop, even across
            // mesh boundaries. Rotate the footprint too, before anisotropic filtering.
            half3 CropPhoto(TEXTURE2D_PARAM(photo, photoSampler), float2 id,
                            float2 uv, float2 du, float2 dv)
            {
                float3 r = frac(id.xyx * float3(0.137, 0.117, 0.091));
                r += dot(r, r.yzx + 23.17);
                float2 offset = frac((r.xx + r.yz) * r.zy);
                float axis = id.x - id.y;
                axis -= 3.0 * round(axis / 3.0);
                float2 cs = float2(1.0 - 1.5 * abs(axis), axis * 0.8660254);
                float2 sn = float2(-cs.y, cs.x);
                return SAMPLE_TEXTURE2D_GRAD(photo, photoSampler,
                    offset + float2(dot(uv, cs), dot(uv, sn)),
                    float2(dot(du, cs), dot(du, sn)), float2(dot(dv, cs), dot(dv, sn))).rgb;
            }

            half3 PatchPhoto(TEXTURE2D_PARAM(photo, photoSampler),
                             float2 uv, float2 du, float2 dv, half3 invMean)
            {
                // Overlap the crops on a triangular lattice. Shifts never enter
                // derivatives or repeat an entire 1K photograph in the same patch.
                float2 lattice = 1.46 * float2(uv.x - 0.5773503 * uv.y, 1.1547005 * uv.y);
                float2 cell = floor(lattice);
                float2 f = frac(lattice);
                float h = 1.0 - f.x - f.y;
                float corner = h < 0.0 ? 1.0 : 0.0;
                float3 w = float3(abs(h), lerp(f, 1.0 - f.yx, corner));
                w = w * w * (3.0 - 2.0 * w);
                w /= w.x + w.y + w.z;
                half3 result = CropPhoto(TEXTURE2D_ARGS(photo, photoSampler), cell + corner, uv, du, dv) * w.x
                    + CropPhoto(TEXTURE2D_ARGS(photo, photoSampler), cell + float2(1,0), uv, du, dv) * w.y
                    + CropPhoto(TEXTURE2D_ARGS(photo, photoSampler), cell + float2(0,1), uv, du, dv) * w.z;
                // Restore some contrast in overlap zones without overdriving dark pores.
                return max(0.0, 1.0 + (result * invMean - 1.0) * min(1.47, rsqrt(dot(w,w))));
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
                    ddx(q) / 256.0, ddy(q) / 256.0).a - 0.5;
            }

            float4 Slope(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_Slopes, sampler_Slopes, uv, 0);
            }

            // Cubic B-spline from four bilinear taps. The mountain shading is independent
            // of triangle diagonals, including where adjacent tile meshes meet.
            float4 Hillside(float2 grid)
            {
                float2 f = frac(grid);
                float2 g = 1.0 - f;
                float2 a = g*g*g / 6.0;
                float2 b = (4.0 - 6.0*f*f + 3.0*f*f*f) / 6.0;
                float2 d = f*f*f / 6.0;
                float2 low = a + b;
                float2 high = 1.0 - low;
                float2 l = (floor(grid) - 0.5 + b / low) / 513.0;
                float2 r = (floor(grid) + 1.5 + d / high) / 513.0;
                float4 north = lerp(Slope(l), Slope(float2(r.x, l.y)), high.x);
                float4 south = lerp(Slope(float2(l.x, r.y)), Slope(r), high.x);
                return lerp(north, south, high.y);
            }

            half4 GroundFragment(Varyings i) : SV_Target
            {
                float2 p = float2(i.world.x, -i.world.z);
                float h = i.world.y;
                float depth = -TransformWorldToView(i.world).z;
                float2 grid = p * (512.0 / 1500.0);
                float4 hill;
                UNITY_BRANCH
                if (h > 38.0) hill = Hillside(grid);
                else hill = Slope((grid + 0.5) / 513.0);
                float2 side = hill.rg * 2.0 - 1.0;
                float3 upper = float3(side.x, sqrt(saturate(1.0 - dot(side, side))), side.y);
                // Raised rock faces carry their own normals. Their second UV marks
                // the embedded foot, while the grid stores deep water here.
                float ledge = 1.0 - step(-0.5, i.extras.y);
                float foot = saturate(-1.0 - i.extras.y);
                float3 n = normalize(lerp(i.normal, upper, (1.0 - ledge) * smoothstep(38.0, 58.0, h)));
                float shelter = hill.a - 0.5;
                float contact = SAMPLE_TEXTURE2D(_Contacts, sampler_Contacts, p / 1500.0).r;
                float steepness = 1.0 - saturate(n.y);
                float2 q = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                float region = Grain(q * 0.026);
                // Warp the meadow at two scales to break up rows in the noise lattice.
                float2 skew = float2(0.94 * p.x + 0.34 * p.y, -0.34 * p.x + 0.94 * p.y);
                float mottle = Grain(skew * 0.17 + float2(2.5, -1.7) * region);
                float clump = Grain(q * 0.87 + float2(1.3 * mottle, 2.7 * region - mottle));
                float weathering = Grain(float2(q.x + h * 0.38, q.y - h * 0.51) * 0.42 + float2(mottle, clump) * 0.55);
                float outcrop = Grain(float2(skew.y + h * 0.7, h - skew.x * 0.82) * 1.07 + 0.84 * weathering);
                float chips = 0.55 * outcrop + 0.45 * clump;
                float detail = 1.0 - smoothstep(24.0, 107.0, depth);
                float2 warp = float2(mottle, region) * 1.1 + float2(region, mottle) * float2(2.1, -0.95);
                float grit = Grain(q * 16.0 + warp * 0.85 + float2(chips, clump) * 0.7);
                float3 micro = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, (q + 0.17 * warp) / 1.53).rgb * 2.0 - 1.0;

                // Shade the biome boundaries at multiple scales. The source IDs stay discrete.
                float variation = 0.36 * mottle + 0.31 * clump + 0.23 * chips + 0.10 * grit;
                float4 mask = smoothstep(0.08, 0.92, i.layers + i.layers * (1.0 - i.layers) *
                    variation * float4(3.4, -3.1, 3.8, -3.3));
                float dry = smoothstep(0.06, 0.94, i.extras.x + i.extras.x * (1.0 - i.extras.x) * variation * 3.3);
                float rock = max(max(mask.b, ledge), smoothstep(0.055, 0.32, steepness + variation * 0.23));
                float sand = mask.r * (1.0 - smoothstep(0.065, 0.34, steepness));
                float tideHeight = h + 0.11 * clump + 0.04 * chips;
                float wet = sand * (1.0 - smoothstep(0.22, 0.68, tideHeight))
                    * smoothstep(-0.68, -0.025, tideHeight);

                // Fractures branch across the rock instead of following elevation.
                float fracture = Grain(float2(skew.x - 0.65 * h, skew.y + 0.37 * h) * 0.28
                    + float2(mottle, region) * 1.8 + float2(weathering, clump) * 0.22);
                rock = max(rock, max(mask.a, smoothstep(66.0, 80.0, h + 7.5 * variation)));

                // Two independently rotated snow footprints. The larger one retains
                // drift shapes beyond the range of individual sunlit grains.
                float2 snowUV = (q + warp + float2(clump, weathering) * 0.10) / 3.0;
                float2 driftUV = (skew + warp.yx * 1.7) / 12.7;
                float2 snowX = ddx(snowUV), snowY = ddy(snowUV);
                float2 driftX = ddx(driftUV), driftY = ddy(driftUV);
                float4 crust = 0.0, bank = 0.0;
                UNITY_BRANCH
                if (h > 55.0 && n.y > 0.42)
                {
                    crust = SAMPLE_TEXTURE2D_GRAD(_SnowTex, sampler_SnowTex, snowUV, snowX, snowY) - 0.5;
                    bank = SAMPLE_TEXTURE2D_GRAD(_SnowTex, sampler_SnowTex, driftUV, driftX, driftY) - 0.5;
                }
                float drift = 0.62 * mottle + 0.35 * bank.a + 0.29 * weathering + 0.33 * shelter;
                float alpine = smoothstep(68.0, 99.0, h + 12.0 * drift + 6.0 * region);
                float scour = smoothstep(0.07, 0.43, steepness + 0.065 * n.x - 0.13 * shelter);
                float deposit = alpine - 1.03 * scour + 0.52 * drift + 0.26 * clump
                    + 0.30 * crust.a + 0.18 * bank.b + 0.12 * grit - 0.23 * fracture;
                float snow = smoothstep(0.36, 0.64, deposit) * smoothstep(55.0, 69.0, h)
                    * smoothstep(0.42, 0.62, n.y);

                // Explicit gradients let us skip the anisotropic photograph taps when
                // a layer is hidden. Normalise by the linear RGB means of each map.
                float3 crag = float3(p.x + warp.x, h + 0.34 * mottle - 0.5 * region, p.y + warp.y) / 3.9;
                float3 cragX = ddx(crag), cragY = ddy(crag);
                float2 meadowUV = PhotoUV((q + warp * 0.68) / 2.0);
                float2 meadowX = ddx(meadowUV), meadowY = ddy(meadowUV);
                float2 sandUV = PhotoUV((skew + warp * 0.78) / 6.3);
                float2 sandX = ddx(sandUV), sandY = ddy(sandUV);
                half3 cliff = half3(1,1,1);
                UNITY_BRANCH
                if (rock * (1.0 - snow) > 0.001)
                {
                    float3 weights = n * n;
                    weights *= weights;
                    weights = max(weights - 0.012, 0.0);
                    weights /= dot(weights, float3(1.0, 1.0, 1.0));
                    half3 invMean = half3(4.31, 6.87, 11.95);
                    cliff = 0.0;
                    UNITY_BRANCH
                    if (weights.x > 0.0)
                        cliff += PatchPhoto(TEXTURE2D_ARGS(_StoneTex, sampler_StoneTex),
                            crag.zy, cragX.zy, cragY.zy, invMean) * weights.x;
                    UNITY_BRANCH
                    if (weights.y > 0.0)
                        cliff += PatchPhoto(TEXTURE2D_ARGS(_StoneTex, sampler_StoneTex), PhotoUV(crag.xz),
                            PhotoUV(cragX.xz), PhotoUV(cragY.xz), invMean) * weights.y;
                    UNITY_BRANCH
                    if (weights.z > 0.0)
                        cliff += PatchPhoto(TEXTURE2D_ARGS(_StoneTex, sampler_StoneTex),
                            crag.xy, cragX.xy, cragY.xy, invMean) * weights.z;
                }
                half3 meadow = half3(1,1,1), beach = half3(1,1,1);
                UNITY_BRANCH
                if (max(rock, max(snow, sand)) < 0.999)
                    meadow = SAMPLE_TEXTURE2D_GRAD(_MeadowTex, sampler_MeadowTex, meadowUV,
                        meadowX, meadowY).rgb * half3(3.15, 4.27, 9.51);
                UNITY_BRANCH
                if (sand > 0.001)
                    beach = PatchPhoto(TEXTURE2D_ARGS(_SandTex, sampler_SandTex), sandUV,
                        sandX, sandY, half3(4.41, 5.77, 9.12));

                float growth = saturate(0.46 + 0.82 * region + 0.75 * mottle - clump * 0.51 - 0.6 * shelter);
                half3 land = lerp(half3(0.065,0.125,0.028), half3(0.224,0.232,0.077), growth);
                float litter = smoothstep(0.22, 0.81, growth + 0.83 * contact - 0.12 * clump);
                land = lerp(land, lerp(half3(0.064,0.114,0.033), half3(0.16,0.092,0.039), litter), mask.g);
                land = lerp(land, lerp(half3(0.193,0.149,0.046), half3(0.354,0.241,0.115), growth), dry);
                land *= lerp(half3(1,1,1), meadow, 0.18 + 0.82 * detail) * (1.0 + clump * 0.29 + grit * 0.16);

                // Follow deep pores and cracks already present in the stone photo.
                float3 luma = float3(0.213, 0.715, 0.072);
                float fissure = 1.0 - smoothstep(0.32, 0.83, dot(cliff, luma) + 0.23 * chips);
                half3 stone = lerp(half3(0.095,0.109,0.128), half3(0.226,0.181,0.139),
                    saturate(0.42 - 0.77 * region + 0.51 * mottle + 0.42 * fracture + 0.32 * weathering));
                stone *= lerp(half3(1,1,1), cliff, 0.62 + 0.38 * detail) * (0.98 + 0.39 * fracture +
                    0.27 * weathering + 0.18 * chips + 0.10 * grit - 0.22 * fissure);
                land = lerp(land, stone, rock);
                // A recessed, blue cast in the troughs and bright powder on the caps.
                float powder = saturate(0.55 + 0.53 * drift + 0.45 * bank.b
                    + 0.52 * crust.a + 0.32 * crust.b - 0.45 * scour);
                half3 frost = lerp(half3(0.26, 0.34, 0.445), half3(0.63, 0.69, 0.75), powder);
                frost *= 1.0 + 0.14 * crust.b + 0.07 * grit + 0.08 * clump;
                land = lerp(land, frost, snow);

                float shingle = smoothstep(0.14, 0.46, grit - 0.29 * chips + 0.21 * mottle);
                half3 tide = half3(0.405,0.316,0.207) * lerp(half3(1.0,1.0,1.0), beach, detail);
                tide *= 1.0 + weathering * 0.12 + chips * 0.13 + grit * 0.10;
                tide = lerp(tide, stone, shingle * (0.41 + 0.45 * clump));
                tide = lerp(tide, half3(0.081,0.106,0.084), saturate(i.extras.y));
                land = lerp(land, tide, sand);

                // The first normal layer follows metre-scale relief and photograph details.
                // Fade the tiny height differences before they alias at grazing angles.
                float fine = 1.0 - smoothstep(4.0, 17.0, depth);
                float relief = lerp(0.019 * chips + fine * 0.003 * grit,
                    0.069 * chips + 0.095 * weathering + 0.14 * fracture - 0.012 * fissure * detail, rock);
                relief = lerp(relief, 0.08 * drift + 0.017 * bank.a + 0.006 * crust.a, snow);
                relief = lerp(relief, 0.009 * clump + fine * (0.0012 * shingle + 0.0016 * grit), sand);
                half3 surfaceDetail = lerp(lerp(meadow, cliff, rock), beach, sand);
                float grainHeight = clamp(dot(surfaceDetail, luma) - 1.0, -0.8, 0.8);
                relief += fine * grainHeight * lerp(lerp(0.0014, 0.007, rock) * (1.0 - snow), 0.0035, sand);
                float3 dx = ddx(i.world), dy = ddy(i.world);
                float resolved = 1.0 - smoothstep(0.004, 0.09, max(dot(dx, dx), dot(dy, dy)));
                float3 tx = cross(dy, n), ty = cross(n, dx);
                float area = dot(dx, tx);
                float3 gradient = (tx * ddx(relief) + ty * ddy(relief)) * (sign(area) / max(abs(area), 1e-8));
                gradient *= rsqrt(1.0 + 2.1 * dot(gradient, gradient));
                // Undo the grain rotation and project onto the hillside tangent plane.
                float3 bump = float3(dot(micro.xy, float2(0.8, 0.6)), 0, dot(micro.xy, float2(0.6, -0.8)));
                bump -= n * dot(n, bump);
                float3 crystals = float3(dot(crust.xy, float2(0.8, 0.6)), 0, dot(crust.xy, float2(0.6, -0.8)));
                float3 drifts = float3(dot(bank.xy, float2(0.94, -0.34)), 0, dot(bank.xy, float2(-0.34, -0.94)));
                float3 snowBump = (0.65 * crystals + 0.44 * drifts) * snow;
                snowBump -= n * dot(n, snowBump);
                float bumpWeight = lerp(lerp(0.19, 0.27, rock), 0.062, snow);
                bumpWeight = lerp(bumpWeight, 0.115 - 0.065 * wet, sand);
                n = normalize(n + snowBump + resolved * (bump * bumpWeight - gradient));

                // Darken indirect light at contacts and in small hollows. Wet quartz
                // reflects sharper light than rough stone, snow or vegetation.
                float cavity = saturate(micro.b * 0.52 - grainHeight * (1.0 - snow) * 0.38 - crust.b * snow);
                float occlusion = hill.b * (1.0 - 0.52 * contact) * (1.0 - foot) *
                    (1.0 - 0.36 * fissure * rock * (1.0 - snow) - 0.22 * cavity * detail);
                float roughness = lerp(0.86, 0.72 - 0.09 * fracture, rock);
                roughness = lerp(roughness, 0.69 - 0.19 * crust.b - 0.11 * bank.a, snow);
                roughness = lerp(roughness, 0.85 - 0.51 * wet, sand);
                roughness += 0.08 * cavity + 0.07 * chips;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(land * (1.0 + region * 0.15 + mottle * 0.17) *
                    (1.0 - 0.50 * wet) * (1.0 - 0.17 * contact) * (1.0 - 0.56 * foot));
                surface.specular = lerp(0.035, 0.021, wet) * smoothstep(-0.10, 0.04, h);
                surface.smoothness = 1.0 - clamp(roughness, 0.30, 1.0);
                surface.occlusion = occlusion;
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
