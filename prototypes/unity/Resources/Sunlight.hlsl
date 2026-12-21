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

// At night, sample the higher cloud canopy, away from the photographed sun.
// One BC7 fetch serves the sky or water in every lighting mode.
float2 LightCoordinates(float3 ray, float3 sun, float2 drift, float moon)
{
    float2 uv = SkyCoordinates(ray, sun, drift);
    return 0.5 + (uv - 0.5) * (1.0 - 0.31 * abs(moon));
}

float3 MoonColour(float moon)
{
    return lerp(float3(1.0, 0.82, 0.62), float3(0.75, 0.87, 1.0), 0.5 + 0.5 * moon);
}

// Both passes use the same exposure, cloud banks and warm light under the sun.
// Only the sky draws a solar disk. The sea integrates it over a rough specular lobe.
float3 SkyRadiance(float3 packedSky, float3 ray, float3 sun, float3 phase, float3 fog, float moon)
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
    if (moon != 0.0)
    {
        float3 night = lerp(float3(0.011, 0.023, 0.061), fog, nearHorizon);
        float3 silver = MoonColour(moon) * (0.016 + 0.105 * facing);
        return night + silver * (y / (0.42 + y));
    }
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

    return cloud;
}

// Reflect the actual low sky at grazing incidence. The skybox beyond the
// far plane and the end of the ocean mesh use the same continuous response.
// The water darkens below the horizon without drawing a separate fog band.
float3 DistantSea(float3 ray, float3 sun, float3 phase, float3 fog, float3 sky, float moon)
{
    float depth = saturate(-ray.y);
    float crossSun = ray.x * sun.z - ray.z * sun.x;
    float facing = saturate(dot(ray.xz, sun.xz));
    float sheen = 0.002 / (0.002 + crossSun * crossSun);
    float3 tint = moon != 0.0 ? MoonColour(moon) * 0.22 : SunColour(phase);
    float3 water = sky * float3(0.53, 0.62, 0.70);
    water += fog * float3(0.035, 0.064, 0.11);
    water += tint * (facing * sheen * 0.31);
    water = lerp(water, fog, phase.z);
    return lerp(sky, water, smoothstep(0.0, 0.008, depth));
}

float DistantSeaWeight(float distanceM, float viewHeight, float submerged)
{
    float grazing = 1.0 - smoothstep(0.002, 0.017, viewHeight);
    float farSea = smoothstep(65.0, 200.0, distanceM) * grazing;
    return lerp(farSea, 1.0f, smoothstep(680.0, 1450.0, distanceM)) * (1.0 - submerged);
}

// Artistic lens magnification. The prototype holds the same sun direction
// across its lighting presets, so daylight also controls the apparent size.
float DiscRadius(float3 sun, float3 phase, float moon)
{
    float low = 1.0 - smoothstep(0.10, 0.51, sun.y);
    float lens = low * (1.0 - phase.x);
    return 0.0065 + lens * (0.016 + 0.002 * phase.y + 0.001 * abs(moon));
}

// Irregular maria and impact rims on the visible lunar hemisphere. Only
// evaluate the fine detail inside the disc. Coordinates stay world-locked.
float MoonSurface(float2 p, float limb)
{
    float grain = sin(32.0 * p.x + 13.0 * p.y + 3.0 * sin(12.0 * p.y)) *
        sin(41.0 * p.y - 17.0 * p.x + 2.0 * sin(16.0 * p.x));
    float worn = 0.04 * grain + 0.065 * sin(11.0 * p.x - 7.0 * p.y);
    float2 west = (p - float2(-0.49, 0.23)) * float2(1.03, 0.70);
    float2 east = p - float2(0.32, 0.20);
    float2 north = p - float2(-0.03, 0.47);
    float basins = min(dot(west, west) - 0.11, dot(east, east) - 0.082);
    basins = min(basins, dot(north, north) - 0.045);
    float maria = 1.0 - smoothstep(-0.04, 0.04, basins + worn);
    float2 crater = p - float2(-0.22, -0.61);
    float rim = 1.0 - smoothstep(0.0, 0.008, abs(dot(crater, crater) - 0.009));
    return (0.52 + 0.58 * limb) * (1.25 - 0.7 * maria + 0.14 * grain + 0.39 * rim);
}

float3 CelestialDisc(float3 ray, float3 sun, float3 phase, float moon, float pixelWidth)
{
    // Use the chord length in full precision, with subtle vertical flattening.
    float radius = DiscRadius(sun, phase, moon);
    float3 delta = ray - sun;
    delta.y *= 1.0 + 0.055 * (1.0 - phase.x);
    float separation = length(delta);
    float edge = clamp(0.55 * pixelWidth, 0.00018, 0.0016);
    float disk = 1.0 - smoothstep(radius - edge, radius + edge, separation);
    float limb = sqrt(saturate(1.0 - separation * separation / (radius * radius)));
    float outside = max(0.0, separation - radius);
    float corona = 0.00016 / (0.00016 + outside * outside);
    float halo = 0.0056 / (0.0056 + separation * separation);
    float above = smoothstep(0.0, 0.08, ray.y);
    if (moon != 0.0)
    {
        float surface = 0.0;
        if (disk > 0.0)
        {
            float2 east = float2(sun.z, -sun.x) * rsqrt(dot(sun.xz, sun.xz));
            float2 p = float2(dot(delta.xz, east), delta.y) / radius;
            surface = MoonSurface(p, limb);
        }
        return MoonColour(moon) * (disk * surface + above * (0.075 * corona + 0.036 * halo));
    }

    float3 tint = SunColour(phase);
    float3 core = lerp(tint, float3(1.0, 0.97, 0.88), 0.48 * limb);
    float intensity = 3.4 + 3.8 * limb;
    float glow = lerp(0.93, 0.28, phase.x) * corona + lerp(0.54, 0.18, phase.x) * halo;
    return (core * disk * intensity + tint * glow * above) * (1.0 - phase.z);
}
#endif
