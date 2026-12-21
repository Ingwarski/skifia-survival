Shader "Skifia/Ground"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Fine slopes, cavity, grain", 2D) = "gray" {}
        [NoScaleOffset] _Slopes ("Shared XZ normals, exposure, shelter", 2D) = "gray" {}
        [NoScaleOffset] _Contacts ("Tree and stone contact", 2D) = "black" {}
        [NoScaleOffset] _MeadowTex ("Meadow albedo", 2D) = "gray" {}
        [NoScaleOffset] _SandTex ("Beach albedo", 2D) = "gray" {}
        [NoScaleOffset] _CliffAlbedo ("Marble cliff albedo", 2D) = "gray" {}
        [NoScaleOffset] _CliffNormal ("Cliff OpenGL normal", 2D) = "bump" {}
        [NoScaleOffset] _CliffArm ("Cliff AO and roughness", 2D) = "white" {}
        [NoScaleOffset] _SnowAlbedo ("Snow albedo", 2D) = "gray" {}
        [NoScaleOffset] _SnowNormal ("Snow OpenGL normal", 2D) = "bump" {}
        [NoScaleOffset] _SnowArm ("Snow AO and roughness", 2D) = "white" {}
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
            TEXTURE2D(_SandTex);
            SAMPLER(sampler_SandTex);
            // Each scan shares one repeat sampler. Only albedo uses sRGB.
            TEXTURE2D(_CliffAlbedo);
            SAMPLER(sampler_CliffAlbedo);
            TEXTURE2D(_CliffNormal);
            TEXTURE2D(_CliffArm);
            TEXTURE2D(_SnowAlbedo);
            SAMPLER(sampler_SnowAlbedo);
            TEXTURE2D(_SnowNormal);
            TEXTURE2D(_SnowArm);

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

            struct RockFace
            {
                half3 colour;
                float2 slope;
                half2 occlusionRoughness;
            };

            RockFace Fractures(float2 uv, float2 dx, float2 dy)
            {
                RockFace face;
                face.colour = SAMPLE_TEXTURE2D_GRAD(_CliffAlbedo, sampler_CliffAlbedo, uv, dx, dy).rgb;
                float3 localNormal = SAMPLE_TEXTURE2D_GRAD(_CliffNormal, sampler_CliffAlbedo, uv, dx, dy).xyz * 2.0 - 1.0;
                // Remove the measured bias of the scan so a distant mip is flat.
                face.slope = (localNormal.xy - float2(0.0475, -0.0156)) / max(localNormal.z, 0.52);
                face.occlusionRoughness = SAMPLE_TEXTURE2D_GRAD(_CliffArm, sampler_CliffAlbedo, uv, dx, dy).rg;
                return face;
            }

            float2 AcrossJoint(float2 uv)
            {
                return float2(0.96 * uv.x - 0.28 * uv.y, 0.28 * uv.x + 0.96 * uv.y);
            }

            RockFace RockProjection(float2 uv, float2 dx, float2 dy, float split)
            {
                // Each bed has its own strike and scale. Follow the cavities while
                // blending so a fracture stays dark across the edge of a stratum.
                RockFace slab = Fractures(uv, dx, dy);
                RockFace chips = Fractures(AcrossJoint(uv) * 1.87 + float2(0.391, 0.662),
                    AcrossJoint(dx) * 1.87, AcrossJoint(dy) * 1.87);
                float t = smoothstep(-0.23, 0.23, split +
                    0.36 * (slab.occlusionRoughness.x - chips.occlusionRoughness.x));
                // Invert the UV rotation before blending tangent slopes.
                float2 aligned = float2(0.96 * chips.slope.x + 0.28 * chips.slope.y,
                                      -0.28 * chips.slope.x + 0.96 * chips.slope.y);
                slab.slope = lerp(slab.slope, aligned, t);
                slab.colour = lerp(slab.colour, chips.colour, t);
                slab.occlusionRoughness = lerp(slab.occlusionRoughness, chips.occlusionRoughness, t);
                return slab;
            }

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 layers : TEXCOORD2;
                half2 extras : TEXCOORD3;
                half fog : TEXCOORD4;
                half2 alpine : TEXCOORD5;
            };

            Varyings GroundVertex(float3 positionOS : POSITION, float3 normalOS : NORMAL,
                                  half4 layers : COLOR, half2 extras : TEXCOORD0, half2 alpine : TEXCOORD1)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.layers = layers;
                o.extras = extras;
                o.alpine = alpine;
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            // Smooth the bump gradient while keeping the original footprint for mip selection.
            float FilteredGrain(float2 q, float2 dx, float2 dy)
            {
                float2 f = frac(q - 0.5);
                float2 eased = q + f * (1.0 - f) * (2.0 * f - 1.0);
                return SAMPLE_TEXTURE2D_GRAD(_Grain, sampler_Grain, eased / 256.0,
                    dx / 256.0, dy / 256.0).a - 0.5;
            }

            float Grain(float2 q)
            {
                return FilteredGrain(q, ddx(q), ddy(q));
            }

            half4 GroundFragment(Varyings i) : SV_Target
            {
                float2 p = float2(i.world.x, -i.world.z);
                float h = i.world.y;
                float depth = -TransformWorldToView(i.world).z;
                float2 grid = p * (512.0 / 1500.0);
                float4 hill = SAMPLE_TEXTURE2D_LOD(_Slopes, sampler_Slopes, (grid + 0.5) / 513.0, 0);
                // Normals, deposition and cavity light belong to the same eroded mesh.
                float3 n = normalize(i.normal);
                float cavityLight = clamp(i.alpine.y, 0.35, 1.0);
                float shelter = hill.a - 0.5;
                float contact = SAMPLE_TEXTURE2D(_Contacts, sampler_Contacts, p / 1500.0).r;
                float steepness = 1.0 - saturate(n.y);
                float2 q = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                // A plan-view warp alone is constant up a vertical wall. Give
                // each octave a different dip above the foothills. Integrating
                // a linear ramp keeps the warp and its first derivative continuous.
                float rise = saturate((h - 38.0) / 12.0);
                float lift = (h - 38.0) * rise - 6.0 * rise * rise;
                float region = Grain((q + lift * float2(-0.93, 0.68)) * 0.026);
                // Warp the meadow at two scales to break up rows in the noise lattice.
                float2 skew = float2(0.94 * p.x + 0.34 * p.y, -0.34 * p.x + 0.94 * p.y);
                float mottle = Grain((skew + lift * float2(0.71, 0.84)) * 0.17 + float2(2.5, -1.7) * region);
                float clump = Grain((q + lift * float2(0.19, -0.77)) * 0.87 + float2(1.3 * mottle, 2.7 * region - mottle));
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
                float rock = max(mask.b, smoothstep(0.055, 0.32, steepness + variation * 0.23));
                float sand = mask.r * (1.0 - smoothstep(0.065, 0.34, steepness));
                float tideHeight = h + 0.11 * clump + 0.04 * chips;
                float wet = sand * (1.0 - smoothstep(0.22, 0.68, tideHeight))
                    * smoothstep(-0.68, -0.025, tideHeight);

                // Fractures branch across the rock instead of following elevation.
                float fracture = Grain(float2(skew.x - 0.65 * h, skew.y + 0.37 * h) * 0.28
                    + float2(mottle, region) * 1.8 + float2(weathering, clump) * 0.22);
                rock = max(rock, max(mask.a, smoothstep(66.0, 80.0, h + 7.5 * variation)));

                // The bank thickness comes from the terrain. Wind and grit feather
                // the exposed rim. They cannot create floating snow on a vertical face.
                float deposit = saturate(i.alpine.x);
                float edge = 4.0 * deposit * (1.0 - deposit);
                float drift = 0.46 * mottle + 0.22 * weathering + 0.32 * shelter;
                // Sample across and down the face, so the stone/snow contact
                // doesn't trace the long diagonals of a steep triangle. Mip
                // selection follows the screen footprint at the far ridge.
                float2 scarp = (skew + lift * float2(0.61, -0.87)) * 2.29 + float2(clump, chips);
                float2 melt = (q + lift * float2(-0.8, 0.43)) * 7.14 + float2(weathering, fracture);
                float2 scarpX = ddx(scarp), scarpY = ddy(scarp);
                float2 meltX = ddx(melt), meltY = ddy(melt);
                float torn = 0.0;
                UNITY_BRANCH
                if (deposit > 0.0 && (deposit < 1.0 || n.y < 0.85))
                    torn = 0.46 * FilteredGrain(scarp, scarpX, scarpY) + 0.26 * FilteredGrain(melt, meltX, meltY);
                float edgeHeight = deposit + edge * (0.38 * clump + 0.23 * chips + 0.12 * grit + 0.24 * drift + torn);
                float ledge = smoothstep(0.46, 0.72, n.y + 0.32 * torn + 0.08 * weathering);
                float snow = smoothstep(0.09, 0.83, edgeHeight) * ledge * smoothstep(0.34, 0.48, n.y);
                float bare = rock * (1.0 - snow);

                // Precompute all derivatives in coherent screen space. Keep the
                // original metre scale of the large beds and twist their strike
                // gradually, independent of which axes are visible.
                float3 crag = (float3(p.x, h, p.y) +
                    float3(0.67 * warp.x, 0.38 * mottle - 0.8 * region, 0.72 * warp.y)) / 8.14;
                float3 cragX = ddx(crag), cragY = ddy(crag);
                float2 snowUV = (q + 0.62 * warp + float2(clump, weathering) * 0.07) / 2.0;
                float2 snowX = ddx(snowUV), snowY = ddy(snowUV);
                float2 bankUV = (skew + warp.yx * 0.85) / 7.63;
                float2 bankX = ddx(bankUV), bankY = ddy(bankUV);
                float2 meadowUV = PhotoUV((q + warp * 0.68) / 2.0);
                float2 meadowX = ddx(meadowUV), meadowY = ddy(meadowUV);
                float2 sandUV = PhotoUV((skew + warp * 0.78) / 6.3);
                float2 sandX = ddx(sandUV), sandY = ddy(sandUV);

                float3 rockSlope = 0.0;
                half3 cliff = half3(1,1,1);
                half2 cliffArm = half2(1.0, 0.87);
                UNITY_BRANCH
                if (bare > 0.001)
                {
                    // The map's axes are east, up, south. Return every measured
                    // slope to Unity world space before tangent-plane projection.
                    float3 weights = max(n * n - 0.085, 0.0);
                    weights = weights * weights * weights;
                    weights /= dot(weights, float3(1.0, 1.0, 1.0));
                    float split = 0.74 * fracture + 0.49 * weathering + 0.48 * mottle - 0.17 * clump;
                    cliff = 0.0;
                    cliffArm = 0.0;
                    UNITY_BRANCH
                    if (weights.x > 0.0)
                    {
                        RockFace wall = RockProjection(crag.zy, cragX.zy, cragY.zy, split);
                        rockSlope += float3(0.0, wall.slope.y, -wall.slope.x) * weights.x;
                        cliff += wall.colour * weights.x;
                        cliffArm += wall.occlusionRoughness * weights.x;
                    }
                    UNITY_BRANCH
                    if (weights.y > 0.0)
                    {
                        RockFace bench = RockProjection(crag.xz, cragX.xz, cragY.xz, split);
                        rockSlope += float3(bench.slope.x, 0.0, -bench.slope.y) * weights.y;
                        cliff += bench.colour * weights.y;
                        cliffArm += bench.occlusionRoughness * weights.y;
                    }
                    UNITY_BRANCH
                    if (weights.z > 0.0)
                    {
                        RockFace cut = RockProjection(crag.xy, cragX.xy, cragY.xy, split);
                        rockSlope += float3(cut.slope, 0.0) * weights.z;
                        cliff += cut.colour * weights.z;
                        cliffArm += cut.occlusionRoughness * weights.z;
                    }
                    // Normalise the sRGB photograph by its measured linear mean.
                    cliff *= half3(3.105, 4.509, 7.267);
                }
                float3 snowSlope = 0.0;
                half3 crust = half3(1,1,1);
                half2 snowArm = half2(1.0, 0.8);
                float glint = 0.0;
                UNITY_BRANCH
                if (snow > 0.001)
                {
                    // Use the large footprint for wind-packed ridges and the
                    // two-metre scan for granular, slightly sparkling crystals.
                    float2 bias = float2(0.152, 0.154);
                    float2 grains = SAMPLE_TEXTURE2D_GRAD(_SnowNormal, sampler_SnowAlbedo,
                        snowUV, snowX, snowY).xy * 2.0 - 1.0 - bias;
                    float2 packedSlope = SAMPLE_TEXTURE2D_GRAD(_SnowNormal, sampler_SnowAlbedo,
                        bankUV, bankX, bankY).xy * 2.0 - 1.0 - bias;
                    float3 crystals = float3(dot(grains, float2(0.8, 0.6)), 0, dot(grains, float2(0.6, -0.8)));
                    float3 drifts = float3(dot(packedSlope, float2(0.94, -0.34)), 0,
                        dot(packedSlope, float2(-0.34, -0.94)));
                    snowSlope = 0.80 * crystals + 0.54 * drifts;
                    crust = SAMPLE_TEXTURE2D_GRAD(_SnowAlbedo, sampler_SnowAlbedo,
                        snowUV, snowX, snowY).rgb * half3(2.639, 2.641, 2.573);
                    crust = clamp(crust, 0.77, 1.26);
                    snowArm = SAMPLE_TEXTURE2D_GRAD(_SnowArm, sampler_SnowAlbedo,
                        snowUV, snowX, snowY).rg;
                    snowArm.x = saturate(0.92 + 1.9 * (snowArm.x - 0.55));
                    // Rare polished facets narrow the specular lobe only while
                    // resolved. Direct light and shadows still govern visibility.
                    glint = smoothstep(0.095, 0.24, dot(grains, grains)) *
                        (1.0 - smoothstep(2.2, 9.0, depth)) * snow;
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

                // The joint pattern of the scan survives in shadow. Modulate its
                // low frequency mineral tint separately from the measured pores.
                float3 luma = float3(0.213, 0.715, 0.072);
                float fissure = 1.0 - smoothstep(0.31, 0.84, cliffArm.x * 0.68 + dot(cliff, luma) * 0.32);
                half3 stone = lerp(half3(0.095,0.109,0.128), half3(0.226,0.181,0.139),
                    saturate(0.42 - 0.77 * region + 0.51 * mottle + 0.42 * fracture + 0.32 * weathering));
                half grey = dot(cliff, luma);
                half3 mineral = lerp(half3(grey, grey, grey), cliff, 0.52);
                stone *= lerp(half3(1,1,1), mineral, 0.70 + 0.30 * detail) * (0.98 + 0.39 * fracture +
                    0.27 * weathering + 0.18 * chips + 0.10 * grit - 0.27 * fissure);
                stone *= lerp(half3(1,1,1), half3(0.73,0.81,0.91) * (0.62 + 0.38 * cavityLight), rock);
                land = lerp(land, stone, rock);
                // Blue light in the compressed rim grades into softer settled
                // powder on the crown. A narrow damp seam hugs exposed stone.
                float powder = saturate(0.41 * deposit + 0.48 * cavityLight + 0.36 * drift - 0.15 * steepness);
                half3 frost = lerp(half3(0.23, 0.32, 0.425), half3(0.61, 0.66, 0.72), powder);
                frost *= crust * (1.0 + 0.07 * grit + 0.09 * clump);
                land *= 1.0 - 0.88 * snow * (1.0 - snow) * bare;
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
                relief = lerp(relief, 0.084 * drift + 0.029 * clump + 0.026 * snow, snow);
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
                float3 scanSlope = rockSlope * bare * 0.92 + snowSlope * snow;
                scanSlope -= n * dot(n, scanSlope);
                scanSlope *= rsqrt(1.0 + 0.54 * dot(scanSlope, scanSlope));
                float bumpWeight = lerp(lerp(0.19, 0.12, rock), 0.052, snow);
                bumpWeight = lerp(bumpWeight, 0.115 - 0.065 * wet, sand);
                n = normalize(n + scanSlope + resolved * (bump * bumpWeight - gradient));

                // Darken indirect light at contacts and in small hollows. Wet quartz
                // reflects sharper light than rough stone, snow or vegetation.
                float cavity = saturate(micro.b * 0.52 - grainHeight * (1.0 - snow) * 0.38);
                float scanAO = lerp(lerp(1.0, max(0.12, cliffArm.x), rock), snowArm.x, snow);
                float occlusion = hill.b * (1.0 - 0.52 * contact) * cavityLight * scanAO *
                    (1.0 - 0.22 * cavity * detail);
                float roughness = lerp(0.86, cliffArm.y - 0.09 * fracture, rock);
                roughness = lerp(roughness, snowArm.y - 0.12 * powder, snow) - 0.39 * glint;
                roughness = lerp(roughness, 0.85 - 0.51 * wet, sand);
                roughness += 0.08 * cavity + 0.07 * chips;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(land * (1.0 + region * 0.15 + mottle * 0.17) *
                    (1.0 - 0.50 * wet) * (1.0 - 0.17 * contact));
                surface.specular = lerp(lerp(0.035, 0.021, wet), 0.024, snow) * smoothstep(-0.10, 0.04, h);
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

        // The opaque surface already contains the snow depth. Depth and directional
        // shadows use the same mesh without additional material taps.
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
