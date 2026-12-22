// Evaluate the shared HLSL on the CPU. This covers radiance before Unity
// applies bloom and tone mapping. The native capture checks cover those.
#include <algorithm>
#include <cmath>
#include <cstdio>

using float2 = float __attribute__((ext_vector_type(2)));
using float3 = float __attribute__((ext_vector_type(3)));
using std::abs;
using std::cos;
using std::sin;
using std::sqrt;
float clamp(float x, float a, float b) { return std::clamp(x, a, b); }
float saturate(float x) { return clamp(x, 0, 1); }
float smoothstep(float a, float b, float x) {
    float t = saturate((x - a) / (b - a));
    return t * t * (3 - 2 * t);
}
float dot(float2 a, float2 b) { return a.x * b.x + a.y * b.y; }
float dot(float3 a, float3 b) { return dot(a.xy, b.xy) + a.z * b.z; }
float length(float3 a) { return std::sqrt(dot(a, a)); }
float rsqrt(float x) { return 1 / std::sqrt(x); }
float min(float a, float b) { return std::min(a, b); }
float max(float a, float b) { return std::max(a, b); }
float3 max(float3 a, float3 b) { return {max(a.x, b.x), max(a.y, b.y), max(a.z, b.z)}; }
template<class T> T lerp(T a, T b, float t) { return a + t * (b - a); }

#define float2(x,y) float2{float(x), float(y)}
#define float3(r,g,b) float3{float(r), float(g), float(b)}
#define UNITY_BRANCH
#include "../../prototypes/unity/Resources/Sunlight.hlsl"
#undef UNITY_BRANCH
#undef float3
#undef float2

#define CHECK(expr) do { if (!(expr)) { std::fprintf(stderr, "%s failed\n", #expr); return 1; } } while (0)

constexpr float degree = 0.0174532925f;
float3 direction(float bearing, float altitude) {
    float yaw = bearing * degree, pitch = altitude * degree;
    return {sin(yaw) * std::cos(pitch), sin(pitch), std::cos(yaw) * std::cos(pitch)};
}

int main() {
    float3 sun = {-0.7464f, 0.225f, -0.6263f};
    sun /= length(sun);
    const float3 fog = {0.54f, 0.62f, 0.72f};
    const float3 white = {1, 1, 1};
    const float3 dawn = {}, day = {1, 0, 0}, dusk = {0, 1, 0}, storm = {0, 0, 1};
    const float pixel = 0.001f;

    // At the visible streak, invert the equal-area disk projection to check
    // that the lookup now samples above the bottom five degrees of the photo.
    float3 low = direction(205.5f, 3);
    float3 away = {-low.x, low.y, -low.z};
    float2 other = (LightCoordinates(away, sun, float2{}, 0) - 0.5f) * (4096.0f / 2040.0f);
    CHECK(std::abs(1 - dot(other, other) - low.y) < 0.001f);
    for (float2 drift : {float2{}, float2{0.021f, 0.008f}, float2{-0.021f, -0.008f}}) {
        float2 offset = (LightCoordinates(low, sun, drift, 0) - 0.5f) * (4096.0f / 2040.0f);
        CHECK(1 - dot(offset, offset) > std::sin(5 * degree));
        // The solar opening at 230 degrees and 13 degrees stays within one texel.
        float2 target = 2040.0f * std::sqrt(1 - std::sin(13 * degree)) *
                        float2{std::sin(230 * degree), std::cos(230 * degree)};
        float2 error = 4096.0f * (LightCoordinates(sun, sun, drift, 0) - 0.5f) - target;
        CHECK(dot(error, error) < 1);
    }

    // At the horizon both passes agree. Half a degree above, local cloud
    // contrast must survive instead of disappearing into a solid strip.
    struct Lighting { float3 light, phase; float moon; };
    for (Lighting mode : {Lighting{sun, dawn, 0}, Lighting{sun, day, 0},
                          Lighting{sun, dusk, 0}, Lighting{sun, storm, 0},
                          Lighting{direction(130, 7), dawn, 1}, Lighting{direction(230, 7), dawn, -1}}) {
        auto [light, phase, moon] = mode;
        for (int bearing = 0; bearing < 360; bearing += 10) {
            float3 ray = direction(bearing, 0);
            float3 sky = SkyRadiance(white, ray, light, phase, fog, moon);
            float3 air = sky + CelestialDisc(ray, light, phase, moon, pixel);
            CHECK(length(air - DistantSea(ray, light, phase, fog, sky, moon)) < 0.001f);
            // A single matching row missed the dark stripe. At half a
            // degree below level, most of the reflected contrast must
            // still be there. Hold illumination fixed to isolate the sea.
            float3 black = {};
            for (float angle : {0.25f, 0.5f, 1.0f, 2.0f, 4.0f, 7.0f}) {
                float3 below = direction(bearing, -angle);
                float3 contrast = DistantSea(below, light, phase, fog, white, moon)
                                - DistantSea(below, light, phase, fog, black, moon);
                for (int c = 0; c < 3; ++c) {
                    CHECK(contrast[c] >= 1.0f - 5.0f * angle * degree);
                    CHECK(contrast[c] <= 1.0001f);
                    if (angle == 7) CHECK(contrast[c] < 0.75f);
                }
            }
            ray = direction(bearing, 0.5f);
            CHECK(length(SkyRadiance(white, ray, light, phase, fog, moon) -
                         SkyRadiance(float3{}, ray, light, phase, fog, moon)) > 0.01f);
        }
        if (moon != 0) {
            float radius = DiscRadius(light, phase, moon);
            CHECK(radius > 2 * DiscRadius(sun, day, 0));
            float3 centre = CelestialDisc(light, light, phase, moon, pixel);
            CHECK((centre.b - centre.r) * moon > 0.05f);
            float3 outside = light + float3{0, 1.5f * radius, 0};
            outside /= length(outside);
            float glow = length(CelestialDisc(outside, light, phase, moon, pixel));
            CHECK(glow > 0.01f && glow < 0.25f);

            // The 65° camera resolves the moon across ~44 scene pixels.
            // Sample the inner 16 px radius (24 px on the Retina captures).
            // Check each half so dark northern seas cannot hide a white south.
            float pitch = 2.0f * std::tan(32.5f * degree) / 1200.0f;
            CHECK(radius / pitch > 20 && radius / pitch < 24);
            for (int half : {-1, 1}) {
                float samples[17 * 33], variation = 0;
                int count = 0;
                for (int y = 0; y <= 16; ++y) {
                    float previous = 0;
                    for (int x = -16; x <= 16; ++x) {
                        if (x * x + y * y > 16 * 16) continue;
                        float3 ray = direction((moon > 0 ? 130 : 230) + x * pitch / degree,
                                               7 + half * y * pitch / degree);
                        float3 rgb = CelestialDisc(ray, light, phase, moon, pitch);
                        float value = max(rgb.r, max(rgb.g, rgb.b));
                        CHECK(value > 0.1f && value < 1.1f);
                        if (previous > 0) variation += abs(value - previous);
                        samples[count++] = value;
                        previous = value;
                    }
                }
                std::sort(samples, samples + count);
                // Reserve headroom for the sky and bloom. Require broad tonal
                // separation as well as small details within each row.
                float highlights = samples[9 * count / 10];
                CHECK(highlights > 0.45f && highlights < 0.9f);
                CHECK(highlights - samples[count / 10] > 0.12f);
                CHECK(variation / (count - 17) > 0.015f);
            }
            // The night lookup must exclude the baked solar opening.
            float2 uv = LightCoordinates(sun, light, float2{}, moon) - 0.5f;
            CHECK(dot(uv, uv) < 0.16f);
        }
    }

    const float3 zenith = {0, 1, 0};
    float3 rim = SkyRadiance(white, zenith, sun, day, fog, 0);
    float3 bank = SkyRadiance(white * 0.90f, zenith, sun, day, fog, 0);
    for (int c = 0; c < 3; ++c) {
        CHECK(rim[c] > bank[c] + 0.02f);
        CHECK(rim[c] < 2.8f);
    }
    CHECK(DiscRadius(sun, dawn, 0) > 2 * DiscRadius(sun, day, 0));
    CHECK(DiscRadius(sun, dusk, 0) > DiscRadius(sun, dawn, 0));
    float3 outside = sun + float3{0, 1.5f * DiscRadius(sun, day, 0), 0};
    outside /= length(outside);
    CHECK(CelestialDisc(sun, sun, day, 0, pixel).r > 3.0f);
    CHECK(CelestialDisc(outside, sun, day, 0, pixel).r < 1.0f);
    CHECK(CelestialDisc(outside, sun, dawn, 0, pixel).r > 3.0f);
    CHECK(CelestialDisc(outside, sun, dusk, 0, pixel).r > 3.0f);
    CHECK(length(CelestialDisc(sun, sun, storm, 0, pixel)) < 0.001f);

    // Compare displacement and both reflection slopes with the old sum
    // of all four swells, including each fade endpoint and its neighbours.
    for (float2 p : {float2{0, 0}, float2{779, 1296}, float2{-49.4f, 103.8f}}) {
        for (float seconds : {0.0f, 6.75f, 116.0f, 3599.0f}) {
            float3 longWaves = Swell(p, float2{0.21f, -0.39f}, 0.084f, 2.08f, seconds)
                             + Swell(p, float2{0.37f, -0.17f}, 0.021f, 2.00f, seconds);
            float3 middle = Swell(p, float2{0.94f, -0.41f}, 0.035f, 3.17f, seconds);
            float3 shortWave = Swell(p, float2{-0.58f, -1.65f}, 0.014f, 4.14f, seconds);
            for (int step = 0; step <= 4900; ++step) {
                float r = step / 100.0f;
                float3 original = longWaves * (1.0f - smoothstep(16, 48, r))
                                + middle * (1.0f - smoothstep(8, 24, r))
                                + shortWave * (1.0f - smoothstep(4, 14, r));
                CHECK(length(SeaWave(p, r, seconds) - original) < 1e-7f);
            }
        }
    }

    CHECK(DistantSeaWeight(200, 0.002f, 0) > 0.9f);
    CHECK(DistantSeaWeight(1500, 0.1f, 0) > 0.99f);
    CHECK(DistantSeaWeight(5, 0.002f, 0) == 0);
    CHECK(DistantSeaWeight(1500, 0, 1) == 0);

    // Sweep a flat, evenly lit sea from the beach and the alpine camera.
    // With no waves or clouds, the blend must not reverse direction at
    // the old fog handoff. Check both sides of the mesh limit as well.
    for (float height : {1.62f, 106.12f}) {
        float previous = 0.0f;
        for (int m = int(height) + 1; m <= 1800; ++m) {
            float depression = height / m;
            float w = DistantSeaWeight(float(m), depression, 0);
            float3 value = SeaColour(float3{}, white, std::exp(-0.00102f * m), w);
            CHECK(value.r >= previous - 1e-6f && value.r <= 1.0f);
            if (m >= 1450) CHECK(value.r == 1.0f);
            if (m > int(height) + 1) CHECK(value.r - previous < 0.025f);
            previous = value.r;
        }
    }
    CHECK(SeaReflectionMip(0.0f) < 1.0f && SeaReflectionMip(0.1f) > 4.0f);
    CHECK(SeaFresnel(0) == 1.0f && SeaFresnel(1) < 0.03f);
    CHECK(SeaColour(white, fog, 1, 0).r == 1.0f);
}
