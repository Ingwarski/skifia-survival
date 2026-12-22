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

// Bend each wave front with a slower cross-swell. Its horizontal
// derivative also turns the reflected light around the curved crest.
float3 Swell(float2 p, float2 k, float amplitude, float speed, float seconds)
{
    float2 across = float2(-k.y, k.x) * 0.41f;
    float bend = dot(p, across) + speed * (0.37f * seconds);
    float phase = dot(p, k) - speed * seconds + 0.81f * sin(bend);
    float2 gradient = k + 0.81f * cos(bend) * across;
    float s = sin(phase);
    float2 slope = gradient * cos(phase) * (1.0f + 0.32f * s);
    return amplitude * float3(s + 0.16f * (s * s - 0.5f), slope.x, slope.y);
}

// Shorter wavelengths fade first as the camera-centred grid spreads out.
// Skip the trigonometry only once both displacement and slope have faded to zero.
float3 SeaWave(float2 p, float radius, float seconds)
{
    UNITY_BRANCH
    if (radius >= 48.0f) return float3(0, 0, 0);
    float3 swell = Swell(p, float2(0.21, -0.39), 0.084f, 2.08f, seconds)
                 + Swell(p, float2(0.37, -0.17), 0.021f, 2.00f, seconds);
    float3 wave = swell * (1.0f - smoothstep(16.0f, 48.0f, radius));
    UNITY_BRANCH
    if (radius < 24.0f)
        wave += Swell(p, float2(0.94, -0.41), 0.035f, 3.17f, seconds) * (1.0f - smoothstep(8.0f, 24.0f, radius));
    UNITY_BRANCH
    if (radius < 14.0f)
        wave += Swell(p, float2(-0.58, -1.65), 0.014f, 4.14f, seconds) * (1.0f - smoothstep(4.0f, 14.0f, radius));
    return wave;
}

// Schlick reflectance for water. Use the wave normal up close and the mean
// surface normal when the camera can no longer resolve individual swells.
float SeaFresnel(float incidence)
{
    float edge = 1.0 - saturate(incidence);
    float edge2 = edge * edge;
    return 0.0204 + 0.9796 * edge2 * edge2 * edge;
}

// Both sides of the mesh boundary use this footprint in the 4096 sky map.
float SeaReflectionMip(float depression)
{
    return 0.7 + 4.0 * smoothstep(0.0, 0.085, depression);
}

// The unresolved ocean is also the atmospheric endpoint of the wave pass.
// Preserve the local sky at grazing incidence. Looking down reveals more
// of the sea colour, with a broad highlight beneath the light source.
float3 DistantSea(float3 ray, float3 sun, float3 phase, float3 fog, float3 sky, float moon)
{
    float fresnel = SeaFresnel(-ray.y);
    float crossSun = ray.x * sun.z - ray.z * sun.x;
    float facing = saturate(dot(ray.xz, sun.xz));
    float sheen = 0.002 / (0.002 + crossSun * crossSun);
    float3 tint = moon != 0.0 ? MoonColour(moon) * 0.22 : SunColour(phase);
    float3 water = fog * float3(0.32, 0.51, 0.68) + tint * (facing * sheen * 0.31);
    return lerp(lerp(water, fog, phase.z), sky, fresnel);
}

float DistantSeaWeight(float distanceM, float viewHeight, float submerged)
{
    float grazing = 1.0 - smoothstep(0.002, 0.055, viewHeight);
    float farSea = smoothstep(40.0, 165.0, distanceM) * grazing;
    return lerp(farSea, 1.0f, smoothstep(200.0, 1450.0, distanceM)) * (1.0 - submerged);
}

// Unresolved waves and atmospheric extinction both approach the same
// background. A second fade to uniform fog would leave a belt below the ridge.
float3 SeaColour(float3 water, float3 background, float transmission, float farWeight)
{
    return lerp(background, water, transmission * (1.0 - farWeight));
}

// Artistic lens magnification. The prototype holds the same sun direction
// across its lighting presets, so daylight also controls the apparent size.
float DiscRadius(float3 sun, float3 phase, float moon)
{
    float low = 1.0 - smoothstep(0.10, 0.51, sun.y);
    float lens = low * (1.0 - phase.x);
    return 0.0065 + lens * (0.016 + 0.002 * phase.y + 0.001 * abs(moon));
}

// The near wall of a crater catches light on the opposite side from its rim.
// Coordinates are in apparent crater radii, compressed towards the limb.
float LunarImpact(float2 q)
{
    float r2 = dot(q, q);
    float light = dot(q, float2(-0.62, 0.78));
    float bowl = 1.0 - smoothstep(0.10, 0.82, r2);
    float rim = smoothstep(0.18, 0.89, r2) * (1.0 - smoothstep(1.0, 2.65, r2));
    return rim * (0.13 + 0.10 * light) - bowl * (0.30 + 0.18 * light);
}

float LunarBasin(float2 p, float2 scale)
{
    float2 q = p * scale;
    return dot(q, q);
}

// The disc spans about 44 scene pixels at high detail. Use broad connected
// seas and a few resolved impact sites. No texture, time or screen-space noise.
float MoonSurface(float2 p, float limb)
{
    float2 warp = float2(sin(7.0 * p.x + 5.0 * p.y + 1.1 * sin(11.0 * p.y)),
                         sin(9.0 * p.y - 4.0 * p.x + 1.2 * sin(12.0 * p.x)));
    float ridges = sin(22.0 * p.x + 14.0 * p.y + 1.7 * warp.y) *
                   sin(20.0 * p.y - 13.0 * p.x + 1.9 * warp.x);
    float grain = sin(38.0 * p.x + 17.0 * p.y - 1.3 * warp.x) *
                  sin(34.0 * p.y - 19.0 * p.x + 1.6 * warp.y);
    float2 q = p + 0.046 * warp + 0.034 * float2(grain, ridges);
    float seas = LunarBasin(q - float2(-0.62, 0.12), float2(3.9, 2.4));
    seas = min(seas, LunarBasin(q - float2(-0.29, 0.49), float2(3.2, 4.1)));
    seas = min(seas, LunarBasin(q - float2(-0.36, -0.21), float2(4.0, 5.3)));
    seas = min(seas, LunarBasin(q - float2(0.24, 0.38), float2(5.5, 5.6)));
    seas = min(seas, LunarBasin(q - float2(0.46, 0.13), float2(4.4, 5.0)));
    seas = min(seas, LunarBasin(q - float2(0.79, 0.30), float2(10.8, 7.5)));
    float maria = 1.0 - smoothstep(0.57, 1.34, seas + 0.24 * grain);
    float land = 0.76 - 0.41 * maria + 0.051 * warp.x + 0.105 * ridges + 0.112 * grain;

    float2 south = p - float2(-0.18, -0.65);
    land += LunarImpact(south * float2(10.5, 13.5));
    land += LunarImpact((p - float2(-0.35, 0.14)) * float2(14.0, 13.0));
    land += LunarImpact((p - float2(0.47, -0.35)) * float2(16.0, 16.0));
    float rays = min(abs(dot(south, float2(0.37, 0.93))), abs(dot(south, float2(-0.84, 0.54))));
    land += 0.12 * (1.0 - smoothstep(0.0, 0.05, rays)) *
            (1.0 - smoothstep(0.01, 0.26, dot(south, south)));
    float shading = 0.61 + 0.36 * limb - 0.065 * p.x + 0.042 * p.y;
    return clamp(land * shading, 0.19, 0.96);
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
        // Keep the glow outside the solid disc so the highlands retain contrast.
        float glow = above * (0.075 * corona + 0.036 * halo);
        return MoonColour(moon) * lerp(glow, surface, disk);
    }

    float3 tint = SunColour(phase);
    float3 core = lerp(tint, float3(1.0, 0.97, 0.88), 0.48 * limb);
    float intensity = 3.4 + 3.8 * limb;
    float glow = lerp(0.93, 0.28, phase.x) * corona + lerp(0.54, 0.18, phase.x) * halo;
    return (core * disk * intensity + tint * glow * above) * (1.0 - phase.z);
}
#endif
