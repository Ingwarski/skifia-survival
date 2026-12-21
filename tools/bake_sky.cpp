// Optional art import for the specific CC0 Radiance source in prototypes/sky/manifest.json.
// The game and build use the packed texture directly. Reimport with C++17 and zlib.
// clang++ -O2 -std=c++17 tools/bake_sky.cpp -lz -o /tmp/bake_sky
// /tmp/bake_sky kloppenheim_06_puresky_8k.hdr SkyLight.png
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <fstream>
#include <stdexcept>
#include <string>
#include <vector>
#include <zlib.h>

namespace {
using Byte = unsigned char;
using RGB = std::array<float, 3>;
constexpr int Width = 8192, Height = Width / 4, Side = 4096;
constexpr float Pi = 3.14159265359f;
constexpr float Radians = Pi / 180;

void require(bool ok) {
    if (!ok) throw std::runtime_error("Unexpected HDR source or failed sky bake");
}

// Read only the upper hemisphere. The lower half is artificial ground in the source.
std::vector<RGB> readSky(const char* path) {
    std::ifstream input(path, std::ios::binary);
    std::string header;
    require(std::getline(input, header) && header == "#?RADIANCE");
    bool rgbe = false;
    while (std::getline(input, header) && !header.empty())
        if (header == "FORMAT=32-bit_rle_rgbe") rgbe = true;
    require(rgbe && std::getline(input, header) && header == "-Y 4096 +X 8192");

    std::vector<RGB> sky(Height * Width);
    std::array<Byte, Width> channels[4];
    auto byte = [&]() { int b = input.get(); require(b >= 0); return b; };
    for (int row = 0; row < Height; ++row) {
        require(byte() == 2 && byte() == 2 && byte() == Width / 256 && byte() == 0);
        for (auto& channel : channels) {
            for (int x = 0; x < Width; ) {
                int code = byte(), count = code > 128 ? code - 128 : code;
                require(count > 0 && x + count <= Width);
                if (code > 128) std::fill_n(channel.data() + x, count, byte());
                else input.read(reinterpret_cast<char*>(channel.data() + x), count);
                require(input.good());
                x += count;
            }
        }
        for (int x = 0; x < Width; ++x) {
            int e = channels[3][x];
            float level = e ? std::ldexp(1.f, e - 136) : 0.f;
            for (int c = 0; c < 3; ++c)
                sky[row * Width + x][c] = channels[c][x] * level;
        }
    }
    return sky;
}

RGB radiance(const std::vector<RGB>& sky, float x, float z) {
    // Undo the equal-area projection from Sunlight.hlsl. Duplicate the horizon
    // through the edge padding so reflection mip levels cannot pick up black.
    float h = std::max(0.f, 1.f - x*x - z*z);
    float elevation = std::asin(h);
    constexpr float source = 4.63623f * Radians; // brightest texel at (5013,1942)
    constexpr float sun = 13.003f * Radians;
    constexpr float turn = (220.31982f - 230.f) * Radians;
    float u = (std::atan2(x, z) + turn) * (Width / (2 * Pi)) - .5f;
    // Map the photographed gap to the directional light, holding both the horizon
    // and zenith fixed. Match the first derivative across the solar elevation.
    float k = source / sun;
    float arc = elevation / sun;
    float t = (elevation - sun) / (Pi / 2 - sun);
    float offset = (sun - source) * (1.f + 6.f*t) + (1.f - 1.46f*k) * (elevation - sun);
    float latitude = arc < 1.f ? elevation * k * (.77f + .23f*arc*arc)
        : elevation - offset * std::exp(-6.f*t) * (1.f-t*t);
    float v = std::clamp(Height - latitude * (Width / (2 * Pi)) - .5f, 0.f, Height - 1.001f);
    int a = (int(std::floor(u)) + Width) % Width, b = (a+1) % Width;
    int j = int(v) * Width;
    float fx = u - std::floor(u), fy = v - std::floor(v);
    RGB sample;
    for (int c = 0; c < 3; ++c) {
        float low = (1-fx) * sky[j+a][c] + fx * sky[j+b][c];
        float high = (1-fx) * sky[j+Width+a][c] + fx * sky[j+Width+b][c];
        sample[c] = ((1-fy) * low + fy * high) * .25f;
    }
    return sample;
}

void write32(std::ofstream& out, uint32_t n) {
    for (int i = 24; i >= 0; i -= 8) out.put(char((n >> i) & 255));
}

void pack(const char* path, const std::vector<RGB>& sky) {
    std::vector<Byte> raw(Side * (Side*3 + 1));
    size_t p = 0;
    for (int y = 0; y < Side; ++y) {
        raw[p++] = 1; // PNG Sub filter
        int previous[3] = {};
        for (int x = 0; x < Side; ++x) {
            auto sample = radiance(sky, (x + .5f - Side/2) / 2040.f, (Side/2 - y - .5f) / 2040.f);
            // Fourth-root RGB retains dark cloud detail as well as HDR highlights.
            // Soften the shoulder together across channels to retain warm cloud rims.
            float peak = *std::max_element(sample.begin(), sample.end());
            float scale = peak > 1.f ? (4.f - 9.f / (peak + 2.f)) / peak : 1.f;
            for (int c = 0; c < 3; ++c) {
                int encoded = std::lround(255.f * std::sqrt(std::sqrt(.25f * scale * sample[c])));
                raw[p++] = Byte(encoded - previous[c]);
                previous[c] = encoded;
            }
        }
    }
    uLongf length = compressBound(raw.size());
    std::vector<Byte> data(length);
    require(compress2(data.data(), &length, raw.data(), raw.size(), 6) == Z_OK);
    std::ofstream out(path, std::ios::binary);
    out.write("\211PNG\r\n\032\n", 8);
    auto chunk = [&](const char* type, const Byte* bytes, uint32_t size) {
        write32(out, size);
        out.write(type, 4);
        auto crc = crc32(0, reinterpret_cast<const Bytef*>(type), 4);
        if (size) {
            out.write(reinterpret_cast<const char*>(bytes), size);
            crc = crc32(crc, bytes, size);
        }
        write32(out, crc);
    };
    Byte header[] = {0,0,Side/256,0,0,0,Side/256,0,8,2,0,0,0};
    chunk("IHDR", header, 13);
    chunk("IDAT", data.data(), length);
    chunk("IEND", nullptr, 0);
    out.close();
    require(out.good());
}
}

int main(int argc, char** argv) {
    if (argc != 3 || std::ifstream(argv[2]).good()) return 2;
    pack(argv[2], readSky(argv[1]));
}
