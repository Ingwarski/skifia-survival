#ifndef SKIFIA_SUNLIGHT
#define SKIFIA_SUNLIGHT

// Lambert azimuthal equal-area disk. North is +Z. No longitude seam or pole
// singularity. The eight-texel rim extends the horizon into the reflection mips.
float2 SkyCoordinates(float3 ray, float3 sun, float2 drift)
{
    float h = saturate(ray.y);
    float movement = smoothstep(0.02, 0.57, h) *
        (1.0 - smoothstep(0.86, 0.995, dot(ray, sun)));
    // The bottom of this panorama has a dark streak at bearing 205.5°.
    // Ease that sector onto clean sky above the streak. The solar opening
    // stays fixed. Reflections use the same coordinates.
    float rim = smoothstep(0.964, 0.992, dot(ray.xz, float2(-0.43051, -0.90259)));
    float radius = 1.0 - 0.048 * rim * (1.0 - smoothstep(0.0, 0.195, h));
    return 0.5 + ray.xz * (0.498046875 * radius * rsqrt(1.0 + h)) + movement * drift;
}

float3 SunColour(float3 phase)
{
    float3 light = lerp(float3(1.0, 0.64, 0.29), float3(1.0, 0.94, 0.82), phase.x);
    return lerp(light, float3(1.0, 0.41, 0.12), phase.y);
}

// The skybox and the ocean must converge to the same directional haze at
// grazing incidence, even when the ridge puts the real sea beyond the far clip.
float3 HorizonHaze(float3 ray, float3 sun, float3 phase, float3 fog)
{
    float forward = saturate(dot(ray.xz, sun.xz));
    float facing = forward * forward;
    facing *= facing;
    float3 warm = lerp(float3(1.21, 0.62, 0.35), float3(1.16, 0.47, 0.23), phase.y);
    float3 glow = lerp(warm, float3(0.92, 0.97, 1.04), phase.x);
    return lerp(fog, glow, facing * (1.0 - phase.z));
}

// Both passes use the same exposure, cloud banks and warm light under the sun.
// Only the sky draws a solar disk. The sea integrates it over a rough specular lobe.
float3 SkyRadiance(float3 packedSky, float3 ray, float3 sun, float3 phase, float3 fog)
{
    float3 squared = packedSky * packedSky;
    float3 light = 4.0 * squared * squared;
    float height = saturate(ray.y);
    float daylight = phase.x, twilight = phase.y, storm = phase.z;
    float nearHorizon = 1.0 - smoothstep(0.015, 0.56, height);
    float forward = saturate(dot(ray, sun));
    float facing = forward * forward;
    facing *= facing;
    float y = dot(light, float3(0.2126, 0.7152, 0.0722));
    float lit = smoothstep(0.16, 0.92, y);
    float blue = smoothstep(0.012, 0.16, light.b - light.r);
    float warmth = nearHorizon * (0.40 + 0.60 * facing) * (1.0 - 0.90 * daylight);

    // Cool skylight in the shadows, warmer direct light on exposed edges.
    // Preserve the blue channel in shafts of warm light. Clipping it to zero
    // leaves a flat yellow band in the shoulder of the neutral tone curve.
    float3 cloud = max(light + (light - y) * 0.23, y * float3(0.29, 0.42 + 0.50 * daylight, 0.34 + 0.30 * daylight));
    cloud *= 1.0 - nearHorizon * 0.33 * lit;
    cloud *= lerp(float3(0.66, 0.81, 1.07), float3(1.22, 1.16, 1.02), lit);
    cloud *= lerp(float3(1.0, 1.0, 1.0), float3(0.61, 0.90, 1.07), blue);
    cloud *= lerp(float3(1.0, 1.0, 1.0), float3(1.84, 0.94, 0.58), warmth);
    cloud *= lerp(float3(1.0, 1.0, 1.0), float3(1.12, 1.24, 1.30), daylight);
    cloud *= lerp(float3(1.0, 1.0, 1.0), float3(0.86, 0.52, 0.63), twilight);
    cloud += float3(0.195, 0.061, 0.018) * (warmth * facing * (0.28 + lit));
    cloud += float3(0.15, 0.019, 0.024) * twilight * nearHorizon;

    // Cloud detail survives a squall, while the direct light disappears.
    float3 overcast = fog * (0.24 + 1.19 * y / (0.3 + y) + 0.16 * nearHorizon);
    cloud = lerp(cloud, overcast, storm);

    // Roll off the daylight highlights before URP exposure and bloom. Scale
    // the three channels together so the bright cloud edges keep their hue.
    float peak = max(cloud.r, max(cloud.g, cloud.b));
    float excess = max(0.0, peak - 0.80);
    float rolloff = excess * excess / ((0.80 + excess) * (1.64 + excess));
    cloud *= 1.0 - daylight * rolloff;

    return lerp(HorizonHaze(ray, sun, phase, fog), cloud, smoothstep(0.0, 0.117 + 0.12 * storm, height));
}

// Also cover the strip between the far clip plane and the geometric horizon
// when the player is high on the ridge. The last ocean vertices use this too.
float3 DistantSea(float3 ray, float3 sun, float3 phase, float3 fog)
{
    float depth = saturate(-ray.y * 9.0);
    float crossSun = ray.x * sun.z - ray.z * sun.x;
    float facing = saturate(1.03 * dot(ray.xz, sun.xz));
    float sheen = 0.028 / (0.028 + crossSun * crossSun);
    float3 sea = fog * lerp(float3(0.70, 0.82, 0.94), float3(0.32, 0.56, 0.72), depth);
    sea += SunColour(phase) * facing * (0.08 + 0.36 * sheen);
    float3 haze = HorizonHaze(ray, sun, phase, fog);
    return lerp(haze, lerp(sea, fog, phase.z), smoothstep(0.0, 0.068, -ray.y));
}

// At beach height the last 770 metres project onto about one pixel. Fade
// by angle too, but leave the near waves and the underwater view alone.
float DistantSeaWeight(float distanceM, float viewHeight, float submerged)
{
    float grazing = 1.0 - smoothstep(0.004, 0.034, viewHeight);
    float air = smoothstep(22.0, 84.0, distanceM) * grazing;
    return lerp(air, 1.0f, smoothstep(680.0, 1450.0, distanceM)) * (1.0 - submerged);
}

float3 SunDisc(float3 ray, float3 sun, float3 phase, float pixelWidth)
{
    // Use the chord length in full precision. A dot product stored in half
    // precision cannot resolve a 0.53 degree disc near the centre of the sun.
    float radius = 0.00465;
    float separation = length(ray - sun);
    float edge = clamp(0.52 * pixelWidth, 0.00018, 0.0016);
    float disk = 1.0 - smoothstep(radius - edge, radius + edge, separation);
    float interior = saturate(1.0 - separation * separation / (radius * radius));
    float corona = 0.00016 / (0.00016 + separation * separation);
    float halo = 0.0056 / (0.0056 + separation * separation);
    float3 tint = SunColour(phase);
    float3 core = lerp(tint, float3(1.0, 0.98, 0.91), 0.64);
    // Daylight already lights the opening in the panorama. Keep a bright
    // centre without blooming the surrounding clouds into a second sun.
    float intensity = (10.0 + 12.0 * sqrt(interior)) * (1.0 - 0.59 * phase.x);
    float glow = lerp(2.35, 0.39, phase.x) * corona + lerp(0.56, 0.19, phase.x) * halo;
    glow *= smoothstep(0.0, 0.13, ray.y);
    return (core * disk * intensity + tint * glow) * (1.0 - phase.z);
}
#endif
