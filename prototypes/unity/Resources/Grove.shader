Shader "Skifia/Grove"
{
    Properties
    {
        [HideInInspector] _BreezeSeconds ("Island time", Float) = 0
        [NoScaleOffset] _StoneTex ("Stone", 2D) = "white" {}
        [NoScaleOffset] _BoulderAlbedo ("Scanned boulder", 2D) = "white" {}
        [NoScaleOffset] _BarkTex ("Pine bark", 2D) = "white" {}
        [NoScaleOffset] _SprigTex ("Sprig", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _BreezeSeconds;
        CBUFFER_END
        TEXTURE2D(_StoneTex);
        SAMPLER(sampler_StoneTex);
        TEXTURE2D(_BoulderAlbedo);
        SAMPLER(sampler_BoulderAlbedo);
        TEXTURE2D(_BarkTex);
        SAMPLER(sampler_BarkTex);
        TEXTURE2D(_SprigTex);
        SAMPLER(sampler_SprigTex);

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 model : TEXCOORD1;
            half3 normal : TEXCOORD2;
            half4 color : TEXCOORD3;
            float2 uv : TEXCOORD4;
            half fog : TEXCOORD5;
        };

        Varyings GroveVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varyings o;
            float2 origin = TransformObjectToWorld(float3(0,0,0)).xz * float2(1,-1);
            o.model = v.positionOS * float3(1,1,-1);
            float2 seed = frac(origin * float2(0.1591, 0.4187));
            float3 pos = v.positionOS;
            o.uv = v.uv;
            // Distant stones use triplanar weights. Keep the scanned mesh
            // positions and texture coordinates intact on the near tier.
            if (v.color.a < 0.02)
            {
                pos.x -= (0.035 + 0.085 * seed.y) * smoothstep(0.64, 1.17, o.model.x + 0.47 * o.model.z);
                pos.y -= 0.095 * seed.x * smoothstep(0.4, 1.32, o.model.y - 0.46 * o.model.z);
                float3 axis = v.normalOS * v.normalOS;
                axis *= axis;
                o.uv = axis.xy / max(axis.x + axis.y + axis.z, 0.0001);
                o.model.xz += 6.0 * seed;
            }
            if (v.color.a >= 0.12)
            {
                if (v.color.a < 0.5) o.uv = seed;
                // Apply the same branch warp to the supporting wood and the
                // needles. The lower trunk meets its stationary capsule.
                float crown = frac(dot(origin, float2(0.2541,0.6181)));
                float radius = length(pos.xz);
                float weight = smoothstep(0.22, 1.15, radius);
                float leader = smoothstep(2.4, 13.2, pos.y);
                // Keep the first whorls heavy and the central leader upright.
                // Vary length and sparsity between trees without flattening
                // the lower tiers or bending the tips into a rounded crown.
                pos.xz *= 1.0 + weight * (lerp(-0.14, 0.12, crown) + dot(o.model.xz, seed - 0.5) * 0.041);
                pos.y += weight * ((0.5 - crown) * radius * 0.10 + dot(o.model.xz, seed - 0.5) * 0.082);
                pos.y += (seed.y - 0.5) * leader * 1.14;
                pos.xz += (seed - 0.5) * leader * leader * 0.62;
                float3 world = TransformObjectToWorld(pos);
                float phase = dot(world.xz, float2(0.34,-0.21)) + _BreezeSeconds * 1.4;
                float gust = sin(phase) + 0.29 * sin(phase * 2.56 + world.y * 1.6);
                o.world = world + float3(1,0.18,-0.35) * ((weight * 0.086 + leader * 0.052) * gust);
            }
            else o.world = TransformObjectToWorld(pos);
            o.clipPos = TransformWorldToHClip(o.world);
            // Average a shoot's own folded surface with the outer envelope
            // of its branch. The two faces of a tuft share one volume normal.
            float3 normalOS = v.normalOS;
            if (v.color.a > 0.5)
            {
                float2 radial = pos.xz * rsqrt(max(dot(pos.xz, pos.xz), 0.04));
                normalOS += float3(radial.x * 0.41, 0.34, radial.y * 0.41);
            }
            o.normal = TransformObjectToWorldNormal(normalOS);
            o.fog = ComputeFogFactor(o.clipPos.z);
            float tint = 0.5 + 0.5 * sin(dot(frac(origin / 64) * 64 - 32, float2(11.1,2.7)));
            o.color = half4(v.color.rgb * lerp(half3(0.68,0.76,0.96), half3(1,1,0.77), tint), v.color.a);
            if (v.color.a > 0.5)
            {
                // Retain the dark pockets between whorls beyond the shadow
                // distance. Only the outer growing ends see the whole sky.
                float exposure = length(o.model.xz) / max(0.32, 3.48 - 0.251 * o.model.y);
                float edge = smoothstep(0.13, 0.87, exposure);
                o.color.rgb *= lerp(half3(0.50,0.59,0.72), half3(1.05,1.04,0.93), edge);
            }
            return o;
        }

        float Speck(float2 cell)
        {
            float3 p = frac(cell.xyx * float3(0.1031,0.11369,0.13787));
            p += dot(p, p.yzx + 19.19);
            return frac((p.x + p.y) * p.z);
        }

        float Grain(float2 p)
        {
            float2 f = frac(p);
            f = f * f * (3 - 2 * f);
            float2 cell = floor(p);
            return lerp(lerp(Speck(cell), Speck(cell + float2(1,0)), f.x),
                        lerp(Speck(cell + float2(0,1)), Speck(cell + 1), f.x), f.y);
        }

        // The same silhouette goes into the colour, depth and shadow passes.
        // Limit the final footprint to retain the elongated sprays. Distant
        // branches would otherwise collapse to isolated pixels on the trunk.
        half3 Foliage(Varyings i)
        {
            float2 dx = ddx(i.uv);
            float2 dy = ddy(i.uv);
            float spread = max(dot(dx, dx), dot(dy, dy));
            float scale = rsqrt(max(1.0, 64.0 * spread));
            half4 shoot = SAMPLE_TEXTURE2D_GRAD(_SprigTex, sampler_SprigTex, i.uv, dx * scale, dy * scale);
            half cutoff = lerp(0.38h, 0.21h, smoothstep(0.0008, 0.012, spread));
            clip(shoot.a - cutoff);
            return shoot.rgb * (1.66h / max(shoot.a, 0.16h));
        }

        half3 Pigment(Varyings i)
        {
            float3 paint = i.color.rgb;
            if (i.color.a > 0.5) return paint * Foliage(i);
            if (i.color.a >= 0.02 && i.color.a < 0.12)
                return SAMPLE_TEXTURE2D(_BoulderAlbedo, sampler_BoulderAlbedo, i.uv).rgb * 1.1h;
            float detail = 1 - smoothstep(12, 57, distance(_WorldSpaceCameraPos, i.world));
            if (detail <= 0) return paint;
            float2 p = i.model.xz + float2(0.51,-0.87) * i.model.y;
            if (i.color.a < 0.12)
            {
                float3 tile = i.model / 2.7;
                float3 stone = SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, tile.zy).rgb * i.uv.x
                    + SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, float2(tile.x, -tile.z)).rgb * i.uv.y
                    + SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, tile.xy).rgb * max(0, 1 - i.uv.x - i.uv.y);
                paint = lerp(paint, stone * float3(0.76, 1.02, 1.44), detail * 0.91);
                float mineral = Grain(p * 3.9) - 0.5;
                float beds = i.model.y * 8 + i.model.x * 1.75 + 1.9 * mineral;
                float vein = Grain(float2(p.x * 3.7,beds)) - 0.5;
                float flecks = Grain(p * 57) - 0.5;
                float exposure = smoothstep(-0.1, 0.59, i.model.y);
                float ridge = abs(vein + 0.62 * mineral);
                float crack = 1 - smoothstep(0.006, 0.053, ridge);
                float quartz = smoothstep(0.36, 0.54, ridge + 0.14 * flecks);
                float wear = 0.36 * mineral + 0.18 * vein + 0.18 * flecks - 0.35 * crack;
                paint *= 1 + detail * (wear - 0.42 * (1 - exposure));
                paint += detail * quartz * float3(0.105, 0.091, 0.069);
                float lichen = smoothstep(0.13, 0.31, mineral + 0.38 * flecks - 0.10 * exposure);
                paint = lerp(paint, float3(0.101, 0.115, 0.043), lichen * detail * 0.81);
            }
            else if (i.color.a < 0.32)
            {
                // Mirror Godot's V axis, including the per-instance offset.
                float2 bark = float2(atan2(i.model.x, i.model.z) / 6.2831853, 0.5 * i.model.y)
                    + i.uv * float2(1, -1);
                float2 dx = ddx(bark);
                float2 dy = ddy(bark);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float3 plates = SAMPLE_TEXTURE2D_GRAD(_BarkTex, sampler_BarkTex, bark, dx, dy).rgb;
                float dry = smoothstep(0.02, 1.14, i.model.y);
                paint = lerp(paint, plates * lerp(float3(0.42, 0.57, 0.36), float3(0.77,0.84,0.87), dry), detail * 0.94);
            }
            else
            {
                // The thin forks keep a darker, finer version of the trunk's
                // bark in the gaps between distinct needle bunches.
                float2 uv = float2(i.model.x - i.model.z * 0.63, i.model.y + i.model.z * 0.78);
                float3 wood = SAMPLE_TEXTURE2D(_BarkTex, sampler_BarkTex, uv * 1.6 + i.uv).rgb;
                paint = lerp(paint, wood * float3(0.44,0.54,0.62), detail * 0.84);
            }
            return paint;
        }

        half4 DepthFragment(Varyings i) : SV_Target
        {
            if (i.color.a > 0.5) Foliage(i);
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "Grove"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroveVertex
            #pragma fragment GroveFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 GroveFragment(Varyings i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 paint = Pigment(i);
                half3 n = normalize(i.normal);
                if (i.color.a <= 0.5) n *= IS_FRONT_VFACE(front, 1, -1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing = dot(n, sun.direction);
                half diffuse = saturate(facing);
                if (i.color.a > 0.5)
                {
                    // Light reaches into a porous tuft from the outer needles.
                    // Warm transmission is strongest towards the sun.
                    half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                    half backlit = saturate(-dot(eye, sun.direction));
                    backlit *= backlit;
                    diffuse = saturate((facing + 0.43h) * 0.67h) + 0.15h * saturate(-facing);
                    diffuse += 0.23h * backlit * backlit;
                    paint *= lerp(half3(0.91,0.96,1.02), half3(1.24,1.11,0.87), backlit);
                }
                half3 light = EvaluateAmbientProbeSRGB(n) + sun.color * diffuse * sun.shadowAttenuation;
                return half4(MixFog(paint * light, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            float3 _LightDirection;
            Varyings ShadowVertex(Attributes v)
            {
                Varyings o = GroveVertex(v);
                float3 world = ApplyShadowBias(o.world, o.normal, _LightDirection);
                o.clipPos = ApplyShadowClamping(TransformWorldToHClip(world));
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroveVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            ENDHLSL
        }
    }
}
