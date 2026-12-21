// Evaluate the shared HLSL on the CPU. This covers radiance before Unity
// applies bloom and tone mapping. The native capture checks cover those.
#include <algorithm>
#include <cmath>
#include <cstdio>

using float2 = float __attribute__((ext_vector_type(2)));
using float3 = float __attribute__((ext_vector_type(3)));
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
float max(float a, float b) { return std::max(a, b); }
float3 max(float3 a, float3 b) { return {max(a.x, b.x), max(a.y, b.y), max(a.z, b.z)}; }
template<class T> T lerp(T a, T b, float t) { return a + t * (b - a); }

#define float2(x,y) float2{float(x), float(y)}
#define float3(r,g,b) float3{float(r), float(g), float(b)}
#include "../../prototypes/unity/Resources/Sunlight.hlsl"
#undef float3
#undef float2

#define CHECK(expr) do { if (!(expr)) { std::fprintf(stderr, "%s failed\n", #expr); return 1; } } while (0)

int main() {
    float3 sun = {-0.7464f, 0.225f, -0.6263f};
    sun /= length(sun);
    const float3 fog = {0.54f, 0.62f, 0.72f};
    const float3 white = {1, 1, 1};
    const float3 dawn = {}, day = {1, 0, 0}, dusk = {0, 1, 0}, storm = {0, 0, 1};
    const float pixel = 0.001f;

    // At the visible streak, invert the equal-area disk projection to check
    // that the lookup now samples above the bottom five degrees of the photo.
    const float degree = 0.0174532925f;
    const float heading = 205.5f * degree, elevation = 3 * degree;
    float3 low = {std::sin(heading) * std::cos(elevation), std::sin(elevation),
                  std::cos(heading) * std::cos(elevation)};
    float3 away = {-low.x, low.y, -low.z};
    float2 other = (SkyCoordinates(away, sun, float2{}) - 0.5f) * (4096.0f / 2040.0f);
    CHECK(std::abs(1 - dot(other, other) - low.y) < 0.001f);
    for (float2 drift : {float2{}, float2{0.021f, 0.008f}, float2{-0.021f, -0.008f}}) {
        float2 offset = (SkyCoordinates(low, sun, drift) - 0.5f) * (4096.0f / 2040.0f);
        CHECK(1 - dot(offset, offset) > std::sin(5 * degree));
        // The solar opening at 230 degrees and 13 degrees stays within one texel.
        float2 target = 2040.0f * std::sqrt(1 - std::sin(13 * degree)) *
                        float2{std::sin(230 * degree), std::cos(230 * degree)};
        float2 error = 4096.0f * (SkyCoordinates(sun, sun, drift) - 0.5f) - target;
        CHECK(dot(error, error) < 1);
    }

    for (float3 phase : {dawn, day, dusk, storm}) {
        for (int i = 0; i < 36; ++i) {
            float angle = i * 10 * degree;
            float3 ray = {std::sin(angle), 0, std::cos(angle)};
            float3 air = SkyRadiance(white, ray, sun, phase, fog) + SunDisc(ray, sun, phase, pixel);
            CHECK(length(air - DistantSea(ray, sun, phase, fog)) < 0.001f);
        }
    }

    const float3 zenith = {0, 1, 0};
    float3 rim = SkyRadiance(white, zenith, sun, day, fog);
    float3 bank = SkyRadiance(white * 0.90f, zenith, sun, day, fog);
    for (int c = 0; c < 3; ++c) {
        CHECK(rim[c] > bank[c] + 0.02f);
        CHECK(rim[c] < 2.8f);
    }
    float3 outside = sun + float3{0, 0.009f, 0};
    outside /= length(outside);
    CHECK(SunDisc(sun, sun, day, pixel).r > 3.0f);
    CHECK(SunDisc(outside, sun, day, pixel).r < 1.0f);
    CHECK(length(SunDisc(sun, sun, storm, pixel)) < 0.001f);

    CHECK(DistantSeaWeight(200, 0.002f, 0) > 0.9f);
    CHECK(DistantSeaWeight(1500, 0.1f, 0) > 0.99f);
    CHECK(DistantSeaWeight(5, 0.002f, 0) == 0);
    CHECK(DistantSeaWeight(1500, 0, 1) == 0);
}
