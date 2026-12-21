using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // Free play holds clear dawn. The loaded route drives weather from the physics clock.
    public sealed class IslandCoast
    {
        private static readonly Vector3 Sun = new Vector3(-0.7464f, 0.2250f, -0.6263f).normalized;
        private static readonly int Seconds = Shader.PropertyToID("_Seconds");
        private readonly Transform eye, sea;
        private readonly Material sky, ocean;
        private readonly IslandSound sound;
        private bool submerged;
        private Vector3 weather;

        public IslandCoast(Transform root, Camera camera)
        {
            eye = camera.transform;
            camera.clearFlags = CameraClearFlags.Skybox;
            var light = new GameObject("MorningSun").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.rotation = Quaternion.LookRotation(-Sun);
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.875f, 0.735f);
            light.intensity = 2.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.93f;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.505f, 0.635f, 0.79f);
            RenderSettings.ambientEquatorColor = new Color(0.525f, 0.55f, 0.585f);
            RenderSettings.ambientGroundColor = new Color(0.305f, 0.276f, 0.24f);

            var fields = new CoastalFields();
            var dawn = fields.Dawn();
            var ripples = fields.Ripples();
            sky = MakeMaterial("Sky", dawn);
            sky.SetTexture("_WaveNoise", ripples);
            RenderSettings.skybox = sky;
            ocean = MakeMaterial("Ocean", dawn);
            ocean.SetTexture("_WaveNoise", ripples);
            ocean.SetTexture("_Bathymetry", Bathymetry());
            ocean.SetVector("_Grid", new Vector4(1f / SharedTerrain.StepM,
                SharedTerrain.Side - 1, SharedTerrain.Origin.y, 0f));
            sea = new GameObject("Sea").transform;
            sea.SetParent(root, false);
            sea.gameObject.AddComponent<MeshFilter>().sharedMesh = Surface();
            var renderer = sea.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ocean;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            SetSubmerged(false);
            UpdateView(0f);
            if (!Application.isBatchMode) sound = new IslandSound(root);
        }

        // R and G hold the low and high bytes of one elevation. Ocean reconstructs
        // the actual mesh triangle even when the renderer has no readable depth copy.
        private static Texture2D Bathymetry()
        {
            var heights = Resources.Load<TextAsset>("Island/heights");
            const int side = SharedTerrain.Side;
            var result = new Texture2D(side, side, TextureFormat.RG16, false, true)
            {
                name = "Shore heights", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            result.SetPixelData(heights.bytes, 0);
            result.Apply(false, true);
            return result;
        }

        private static Material MakeMaterial(string name, Cubemap dawn)
        {
            var shader = Resources.Load<Shader>(name);
            if (!shader) throw new System.InvalidOperationException($"Missing {name} shader.");
            var material = new Material(shader);
            material.SetTexture("_Dawn", dawn);
            material.SetVector("_SunDirection", Sun);
            return material;
        }

        private void SetSubmerged(bool value)
        {
            submerged = value;
            sky.SetFloat("_Submerged", value ? 1f : 0f);
            ocean.SetFloat("_Submerged", value ? 1f : 0f);
            SetFog();
        }

        private void SetFog()
        {
            if (submerged)
            {
                RenderSettings.fogColor = new Color(.095f, .415f, .485f);
                RenderSettings.fogDensity = .095f;
                return;
            }
            Color air = Color.Lerp(new Color(.78f, .817f, .862f), new Color(.665f, .784f, .884f), weather.x);
            air = Color.Lerp(air, new Color(.80f, .677f, .604f), weather.y);
            RenderSettings.fogColor = Color.Lerp(air, new Color(.31f, .38f, .46f), weather.z);
            RenderSettings.fogDensity = .00102f - .00031f * weather.x + .0067f * weather.z;
        }

        public void Weather(float day, float dusk, float storm)
        {
            var phase = new Vector3(day, dusk, storm);
            if (weather.Equals(phase)) return;
            weather = phase;
            Light light = RenderSettings.sun;
            Color tint = Color.Lerp(new Color(1f, .875f, .735f), new Color(1f, .972f, .925f), day);
            light.color = Color.Lerp(Color.Lerp(tint, new Color(1f, .745f, .555f), dusk),
                new Color(.66f, .74f, .84f), storm);
            light.intensity = 2.25f + .47f * day - .75f * dusk - .93f * storm;
            RenderSettings.ambientSkyColor = new Color(.505f, .635f, .79f)
                * (1f + .08f * day - .105f * dusk - .13f * storm);
            sky.SetFloat("_Day", day);
            sky.SetFloat("_Dusk", dusk);
            sky.SetFloat("_Storm", storm);
            ocean.SetVector("_WeatherPhase", phase);
            if (!submerged) SetFog();
        }

        public void UpdateView(float seconds)
        {
            Vector3 p = eye.position;
            sea.position = new Vector3(p.x, 0f, p.z);
            ocean.SetFloat(Seconds, seconds);
            sky.SetFloat(Seconds, seconds);
            if (submerged && p.y > 0.04f) SetSubmerged(false);
            else if (!submerged && p.y < -0.04f) SetSubmerged(true);
        }

        public void Listen(IslandWalker walker, int biome) => sound?.Listen(walker, biome);
        public void Pause(bool paused) => sound?.Pause(paused);

        private static Mesh Surface()
        {
            const int steps = 160, side = steps + 1;
            var vertices = new Vector3[side * side];
            var indices = new int[6 * steps * steps];
            // Keep the 160² mesh, but spend most of its samples where breakers
            // actually displace the surface. The outer grid reaches the horizon.
            float Offset(int i)
            {
                int j = i - steps / 2;
                float r = Mathf.Abs(j);
                float near = Mathf.Max(0f, r - 12f) / 68f;
                float outer = Mathf.Max(0f, r - 64f) / 16f;
                return Mathf.Sign(j) * (0.10f * r + 56f * near * near * near
                    + 1736f * outer * outer * outer * outer * outer);
            }

            int k = 0;
            for (int z = 0; z < side; ++z)
            for (int x = 0; x < side; ++x)
            {
                int i = x + side * z;
                vertices[i] = new Vector3(Offset(x), 0, Offset(z));
                if (x == steps || z == steps) continue;
                indices[k++] = i;
                indices[k++] = i + side;
                indices[k++] = i + 1;
                indices[k++] = i + 1;
                indices[k++] = i + side;
                indices[k++] = i + side + 1;
            }
            var mesh = new Mesh { name = "Sea", vertices = vertices, triangles = indices };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3600f, 0.5f, 3600f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Two small textures generated once, with no recordings, downloads or per-frame cloud noise.
        private sealed class CoastalFields
        {
            private const int Side = 256;
            private readonly float[] lattice = new float[Side * Side];

            public CoastalFields()
            {
                // The sky and sea use the same deterministic 16-bit lattice.
                for (int i = 0; i < lattice.Length; ++i)
                {
                    int n = (i * 25173 + 1701) & 65535;
                    n = ((n ^ (n >> 7)) * 13807 + 12345) & 65535;
                    n = ((n ^ (n >> 5)) * 31243) & 65535;
                    lattice[i] = n / 65535f;
                }
            }

            private float Noise(float x, float y, int mask = Side - 1)
            {
                int col = Mathf.FloorToInt(x), row = Mathf.FloorToInt(y);
                x -= col;
                y -= row;
                x = x * x * (3f - 2f * x);
                y = y * y * (3f - 2f * y);
                int a = col & mask, b = (col + 1) & mask;
                int u = (row & mask) * Side, v = ((row + 1) & mask) * Side;
                float top = Mathf.LerpUnclamped(lattice[a + u], lattice[b + u], x);
                float bottom = Mathf.LerpUnclamped(lattice[a + v], lattice[b + v], x);
                return Mathf.LerpUnclamped(top, bottom, y);
            }

            // Tile a continuous density field for the broken foam.
            // Two currents fold the large pockets over each other. The integer
            // rotations keep every octave periodic across both texture seams.
            private float Froth(float u, float v)
            {
                float x = 16f * u, y = 16f * v;
                float across = Noise((x + y) * .5f + 2.13f, (y - x) * .5f + 3.85f, 7) - .5f;
                float along = Noise(y + 5.71f, -x + 9.48f, 15) - .5f;
                float a = x + 2.7f * across - .63f * along;
                float b = y + 1.9f * along + .72f * across;
                float pocket = Noise(a, b, 15);
                float streak = Noise(2f * a + b + 1.51f, 2f * b - a + 6.47f, 15);
                float spray = Noise(5f * x - 3f * y + 3f * along, 3f * x + 5f * y - 4f * across, 15);
                return Smooth(.26f, .73f, .43f * pocket + .32f * streak + .25f * spray);
            }

            public Texture2D Ripples()
            {
                var samples = new float[Side * Side];
                for (int i = 0; i < samples.Length; ++i)
                {
                    float u = (float)(i % Side) / Side, v = (float)(i / Side) / Side;
                    for (int size = 8; size <= 64; size *= 2)
                        samples[i] += (4.25f / size) * Noise(size * u, size * v, size - 1);
                }
                // Two wrapped gradients, wave height and foam in a single filtered tap.
                var pixels = new Color32[samples.Length];
                for (int i = 0; i < pixels.Length; ++i)
                {
                    int right = i % Side == Side - 1 ? i + 1 - Side : i + 1;
                    int left = i % Side == 0 ? i + Side - 1 : i - 1;
                    float dx = .5f * (samples[right] - samples[left]);
                    float dz = .5f * (samples[(i + Side) % samples.Length]
                        - samples[(i - Side + samples.Length) % samples.Length]);
                    float foam = Froth((float)(i % Side) / Side, (float)(i / Side) / Side);
                    pixels[i] = new Color(128f / 255f + 4f * dx, 128f / 255f + 4f * dz, samples[i], foam);
                }
                var result = new Texture2D(Side, Side, TextureFormat.RGBA32, true, true)
                {
                    name = "Crossing ripples", wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear, anisoLevel = 1
                };
                result.SetPixels32(pixels);
                result.Apply(true, true);
                return result;
            }

            private static Vector3 FaceRay(CubemapFace face, float u, float v)
            {
                switch (face)
                {
                    case CubemapFace.PositiveX: return new Vector3(1, -v, -u);
                    case CubemapFace.NegativeX: return new Vector3(-1, -v, u);
                    case CubemapFace.PositiveY: return new Vector3(u, 1, v);
                    case CubemapFace.NegativeY: return new Vector3(u, -1, -v);
                    case CubemapFace.PositiveZ: return new Vector3(u, -v, 1);
                    default: return new Vector3(-u, -v, -1);
                }
            }

            private float Clouds(float x, float y)
            {
                float mass = 0f, weight = 0.51f;
                for (int i = 0; i < 5; ++i)
                {
                    mass += weight * Noise(x, y);
                    float nextX = 1.61f * x - 1.23f * y + 12.7f;
                    y = 1.23f * x + 1.61f * y + 9.6f;
                    x = nextX;
                    weight *= 0.5f;
                }
                return mass;
            }

            private static float Smooth(float a, float b, float v) =>
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

            private Color Radiance(Vector3 ray)
            {
                var floor = new Color(0.09f, 0.105f, 0.10f, 0f);
                if (ray.y < -0.2f) return floor;
                float h = Mathf.Max(ray.y, 0f), facing = Mathf.Max(Vector3.Dot(ray, Sun), 0f);
                Color horizon = Color.Lerp(new Color(.516f, .638f, .754f, 0f),
                    new Color(1.09f, .626f, .34f, 0f), Mathf.Pow(facing, 4f));
                Color air = Color.Lerp(new Color(.019f, .117f, .329f, 0f), horizon, Mathf.Exp(-4.75f * h));
                air += new Color(1f, .645f, .332f, 0f) *
                    (.094f * Mathf.Pow(facing, 12f) + .36f * Mathf.Pow(facing, 68f));
                if (h <= .02f) return Color.Lerp(floor, air, Smooth(-.2f, 0f, ray.y));

                // Domain warping rounds the cloud banks and breaks up regular rows.
                // Bake their shadows into radiance once. Alpha keeps the silhouette
                // separate for finer wind-driven detail in the visible sky.
                float x = 13f + ray.x * 1.42f / (h + .062f);
                float y = 31f - ray.z * 1.86f / (h + .062f);
                x += .72f * Noise(x * .78f, y * .78f) + .13f * Noise(x * 2.2f, y * 2.2f);
                y += .51f * Noise(y + 17.4f, x * .9f);
                float cloud = Clouds(x, y);
                if (cloud <= .46f) return air;
                float upSun = Clouds(x + .146f * Sun.x, y - .146f * Sun.z);
                float edge = Mathf.Clamp01(.13f + (cloud - upSun) * 4.9f);
                float cover = Smooth(.46f, .63f, cloud) * Smooth(.02f, .14f, h);
                cover *= 1f - Smooth(.983f, .9998f, facing);
                Color shade = Color.Lerp(new Color(.707f, .729f, .784f),
                    new Color(.149f, .189f, .27f), Smooth(.50f, .79f, cloud));
                shade += new Color(1f, .71f, .44f) * (.48f * edge + .167f * Mathf.Pow(facing, 8f));
                var result = Color.Lerp(air, shade, .94f * cover);
                result.a = cover;
                return result;
            }

            public Cubemap Dawn()
            {
                var cube = new Cubemap(Side, TextureFormat.RGBAHalf, true)
                {
                    name = "Dawn", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color[Side * Side];
                for (int i = 0; i < 6; ++i)
                {
                    var face = (CubemapFace)i;
                    for (int y = 0; y < Side; ++y)
                    for (int x = 0; x < Side; ++x)
                    {
                        float u = (2f * x + 1f) / Side - 1f;
                        float v = (2f * y + 1f) / Side - 1f;
                        pixels[y * Side + x] = Radiance(FaceRay(face, u, v).normalized);
                    }
                    cube.SetPixels(pixels, face);
                }
                cube.Apply(true, true);
                return cube;
            }
        }
    }
}
