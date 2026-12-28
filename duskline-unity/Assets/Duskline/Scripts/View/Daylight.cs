using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Duskline
{
    /// Time of day: four hand-tuned skies, soft changes between them, a slow cycle through all four, and
    /// the shadow map that follows the sun.
    public class Daylight
    {
        public static readonly string[] Names = { "dawn", "day", "dusk", "night", "cycle" };
        const float HOLD = 75f;                       // cycle: seconds spent at each time
        const int MW = 608, MH = 714;                 // shadow map, 1.5 m per texel
        const int HW = 912, HH = 1072;                // height map, 1 m per texel
        const int SW = 304, SH = 357;                 // open-sky map, 3 m per texel
        const float TOP = 300f;

        static readonly string[] Ids = { "_SunCol", "_DiscCol", "_HaloCol", "_FarCol", "_NearCol", "_MidFar", "_MidNear", "_TopCol", "_AmbLow", "_AmbHigh", "_WarmCol", "_CloudDark", "_CloudLit", "_Night" };
        const int LAMPS = 3;                          // the first three belong to the sun itself and fade with it

        class Mood
        {
            public Vector3 sun; public Vector4[] c;
            public Mood(Vector3 s, params float[] f)
            {
                sun = G.Norm(s); c = new Vector4[Ids.Length];
                for (int i = 0; i < 13; i++) c[i] = new Vector4(f[i * 3], f[i * 3 + 1], f[i * 3 + 2], 0);
                c[13] = new Vector4(f[39], f[40], f[41], f[42]);
            }
        }

        // In the order of Ids; the last four are lamps, share of windows lit, stars, haze.
        static readonly Mood[] Moods = {
            new Mood(new Vector3(-0.42f, 0.20f, 0.885f), 1.75f, 0.98f, 0.58f, 5.0f, 3.6f, 2.2f, 1.0f, 0.62f, 0.36f, 0.50f, 0.42f, 0.56f, 1.10f, 0.68f, 0.44f, 0.30f, 0.33f, 0.56f, 0.62f, 0.50f, 0.58f, 0.085f, 0.145f, 0.36f,
                0.30f, 0.25f, 0.30f, 0.42f, 0.45f, 0.66f, 0.22f, 0.14f, 0.12f, 0.42f, 0.36f, 0.50f, 1.30f, 0.80f, 0.62f, 0.45f, 0.50f, 0.10f, 1.9f),
            new Mood(new Vector3(0.40f, 0.84f, -0.42f), 2.10f, 1.85f, 1.50f, 7.0f, 6.6f, 6.0f, 0.55f, 0.50f, 0.42f, 0.50f, 0.66f, 0.86f, 0.66f, 0.77f, 0.90f, 0.26f, 0.47f, 0.82f, 0.38f, 0.57f, 0.86f, 0.085f, 0.225f, 0.56f,
                0.80f, 0.75f, 0.72f, 0.90f, 1.00f, 1.18f, 0.10f, 0.09f, 0.07f, 0.66f, 0.72f, 0.82f, 1.35f, 1.30f, 1.25f, 0.0f, 0.07f, 0.0f, 0.95f),
            new Mood(new Vector3(0.0992f, 0.0843f, -0.9915f), 1.45f, 0.54f, 0.22f, 5.0f, 2.8f, 1.3f, 1.30f, 0.50f, 0.18f, 0.200f, 0.105f, 0.215f, 1.05f, 0.40f, 0.175f, 0.085f, 0.060f, 0.170f, 0.330f, 0.120f, 0.220f, 0.018f, 0.020f, 0.072f,
                0.230f, 0.150f, 0.210f, 0.350f, 0.325f, 0.470f, 0.460f, 0.170f, 0.140f, 0.130f, 0.080f, 0.170f, 1.10f, 0.40f, 0.27f, 1.0f, 1.0f, 0.6f, 1.0f),
            new Mood(new Vector3(-0.45f, 0.52f, -0.73f), 0.30f, 0.40f, 0.68f, 1.6f, 1.7f, 1.9f, 0.10f, 0.13f, 0.22f, 0.150f, 0.095f, 0.145f, 0.180f, 0.130f, 0.190f, 0.040f, 0.050f, 0.120f, 0.060f, 0.075f, 0.165f, 0.010f, 0.016f, 0.050f,
                0.235f, 0.170f, 0.225f, 0.215f, 0.260f, 0.460f, 0.045f, 0.030f, 0.045f, 0.045f, 0.045f, 0.085f, 0.22f, 0.24f, 0.36f, 1.25f, 1.18f, 1.3f, 0.9f),
        };

        public string choice = "dusk";
        public Vector3 sun = Moods[2].sun;
        public Vector4 night;                          // as the shaders see it
        Mood _from = Moods[2], _to = Moods[2];
        readonly Vector4[] _now = new Vector4[Ids.Length], _start = new Vector4[Ids.Length];
        float _k = 1f, _length = 2.6f, _held;
        int _step = 2;                                 // cycle: index of the time we are at
        readonly float[] _heights = new float[HW * HH];
        readonly Texture2D _shadow, _sky, _map, _look, _noise;       // held here, or Unity would clear them out: shaders do not count as users
        const int LW = 32, LH = 128;                  // the painted sky
        readonly ushort[] _paint = new ushort[LW * LH * 4];
        Task<ushort[]> _baking; Vector3 _bakingFor;

        public Daylight(City city)
        {
            // Height map: buildings only. Things that hang in the air (bridges, cranes) cast nothing.
            var look = new Color32[HW * HH];
            foreach (City.Part p in city.parts)
            {
                if (p.style > Style.Plain || p.hi.y - p.lo.y <= 2.5f || (p.lo.y >= 1f && p.lo.y <= 20f) || Mathf.Abs(p.hi.x - p.lo.x - 26.8f) < 0.01f) continue;
                int x0 = Mathf.Clamp(Mathf.RoundToInt(p.lo.x) + HW / 2, 0, HW), x1 = Mathf.Clamp(Mathf.RoundToInt(p.hi.x) + HW / 2, 0, HW);
                int z0 = Mathf.Clamp(Mathf.RoundToInt(p.lo.z) + HH / 2, 0, HH), z1 = Mathf.Clamp(Mathf.RoundToInt(p.hi.z) + HH / 2, 0, HH);
                for (int z = z0; z < z1; z++) for (int x = x0; x < x1; x++)
                {
                    int q = z * HW + x; if (_heights[q] >= p.hi.y) continue;
                    _heights[q] = p.hi.y; look[q] = new Color32((byte)(p.tint.x * 255f), (byte)(p.tint.y * 255f), (byte)(p.tint.z * 255f), (byte)Mathf.Min(255f, p.hi.y / TOP * 255f));
                }
            }
            // The same city as a picture, for windows and puddles to mirror.
            _map = new Texture2D(HW, HH, TextureFormat.RGBA32, false, true) { name = "City map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _map.SetPixels32(look); _map.Apply(false, false);
            Shader.SetGlobalTexture("_CityMap", _map);
            _shadow = new Texture2D(MW, MH, TextureFormat.RHalf, false, true) { name = "Shadow map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _sky = new Texture2D(SW, SH, TextureFormat.RGHalf, false, true) { name = "Open sky map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _sky.SetPixelData(BakeSky(), 0); _sky.Apply(false, false);
            _look = new Texture2D(LW, LH, TextureFormat.RGBAHalf, false, true) { name = "Sky colours", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Shader.SetGlobalTexture("_SkyLook", _look);
            _noise = new Texture2D(128, 128, TextureFormat.RGBA32, false, true) { name = "Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var dots = new Color32[128 * 128]; var dice = new City.Rng(4242); byte Roll() => (byte)(dice.Next() * 255.99);
            for (int q = 0; q < dots.Length; q++) { byte a = Roll(), b = Roll(), c = Roll(); dots[q] = new Color32(a, b, c, Roll()); }
            _noise.SetPixels32(dots); _noise.Apply(false, true);
            Shader.SetGlobalTexture("_NoiseMap", _noise);
            Shader.SetGlobalTexture("_ShadowMap", _shadow);
            Shader.SetGlobalTexture("_SkyMap", _sky);
        }

        float Height(float x, float z)
        {
            x = x + HW * 0.5f - 0.5f; z = z + HH * 0.5f - 0.5f;
            int i = (int)x, k = (int)z;
            if (x < 0f || z < 0f || i >= HW - 1 || k >= HH - 1) return 0f;
            float fx = x - i, fz = z - k; int q = k * HW + i;
            float a = _heights[q] + (_heights[q + 1] - _heights[q]) * fx, b = _heights[q + HW] + (_heights[q + HW + 1] - _heights[q + HW]) * fx;
            return a + (b - a) * fz;
        }

        /// From every spot, march towards the sun over the height map: how high is the edge of the shadow here?
        ushort[] Bake(Vector3 toward)
        {
            var o = new ushort[MW * MH];
            float flat = Mathf.Max(G.Flat(toward), 0.02f), rise = Mathf.Max(toward.y, 0.02f) / flat, dx = toward.x / flat, dz = toward.z / flat;
            float reach = Mathf.Min(1100f, 240f / rise), stride = Mathf.Max(1.6f, reach / 110f);
            Parallel.For(0, MH, row =>
            {
                float z = ((row + 0.5f) / MH - 0.5f) * HH;
                for (int col = 0; col < MW; col++)
                {
                    float x = ((col + 0.5f) / MW - 0.5f) * HW, best = 0f;
                    for (float s = 1.6f; s < reach && 240f - s * rise > best; s += stride) best = Mathf.Max(best, Height(x + dx * s, z + dz * s) - s * rise);
                    o[row * MW + col] = Half(best / TOP);
                }
            });
            return o;
        }

        static readonly float[] Rings = { 3f, 6f, 10f, 15f, 22f, 32f, 46f, 66f };

        /// How much open sky each spot on the ground sees, and how high the walls round it go.
        ushort[] BakeSky()
        {
            var o = new ushort[SW * SH * 2];
            Parallel.For(0, SH, row =>
            {
                float z = ((row + 0.5f) / SH - 0.5f) * HH;
                for (int col = 0; col < SW; col++)
                {
                    float x = ((col + 0.5f) / SW - 0.5f) * HW, seen = 0f, high = 0f;
                    for (int d = 0; d < 12; d++)
                    {
                        float dx = Mathf.Cos(d * G.Tau / 12f), dz = Mathf.Sin(d * G.Tau / 12f), best = 0f, h = 0f;
                        foreach (float s in Rings) { float q = Height(x + dx * s, z + dz * s); if (q / s > best) { best = q / s; h = q; } }
                        seen += 1f / (1f + best * best); high += h;
                    }
                    o[(row * SW + col) * 2] = Half(seen / 12f); o[(row * SW + col) * 2 + 1] = Half(high / 12f / TOP);
                }
            });
            return o;
        }

        /// 16-bit float, for 0 and up.
        static ushort Half(float f)
        {
            if (f < 6.2e-5f) return 0;
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(Mathf.Min(f, 60000f)), 0);
            return (ushort)((((bits >> 23) & 255) - 112) << 10 | (bits & 0x7fffff) >> 13);
        }

        /// Pick a time by name. now = no fade.
        public void SetTime(string what, bool now = false)
        {
            choice = what; _held = 0f;
            int k = Array.IndexOf(Names, what);
            if (k < 4) _step = k;
            Go(Moods[_step], now ? 0f : 2.6f);
        }

        void Go(Mood to, float seconds)
        {
            Array.Copy(_now, _start, _now.Length);
            _from = _to; _to = to; _length = seconds; _k = seconds > 0f ? 0f : 1f;
            _bakingFor = to.sun;
            if (seconds == 0f) { sun = to.sun; _baking = null; Upload(Bake(sun)); }
            else { Vector3 s = to.sun; _baking = Task.Run(() => Bake(s)); }      // off the main thread; ready long before the sun has moved
            Apply();
        }

        void Upload(ushort[] map) { _shadow.SetPixelData(map, 0); _shadow.Apply(false, false); }

        public void Update(float dt)
        {
            if (choice == "cycle" && _k >= 1f && (_held += dt) > HOLD)
            {
                _held = 0f; _step = (_step + 1) % 4;
                Go(Moods[_step], 14f);
            }
            if (_k >= 1f) return;
            float next = Mathf.Min(1f, _k + dt / _length);
            // The old sun fades out, the new one fades in from where it belongs.
            if (next >= 0.5f && sun != _to.sun)
            {
                if (!_baking.IsCompleted) next = 0.5f - 1e-4f;
                else { sun = _to.sun; Upload(_baking.Result); }
            }
            _k = next;
            Apply();
        }

        void Apply()
        {
            float s = G.Smooth(0f, 1f, _k), lamp = Mathf.Abs(2f * s - 1f);
            Shader.SetGlobalVector("_SunDir", new Vector4(sun.x, sun.y, sun.z, 0));
            for (int i = 0; i < Ids.Length; i++)
            {
                Vector4 a = _start[i], b = _to.c[i], v;
                if (_k >= 1f) v = b;
                else if (i < LAMPS && _from != _to) { v = s < 0.5f ? a : b; v = new Vector4(v.x * lamp, v.y * lamp, v.z * lamp, 0); }
                else v = new Vector4(a.x + (b.x - a.x) * s, a.y + (b.y - a.y) * s, a.z + (b.z - a.z) * s, a.w + (b.w - a.w) * s);
                _now[i] = v;
                Shader.SetGlobalVector(Ids[i], v);
            }
            night = _now[13]; Paint();
        }

        /// The clear sky for every height and every angle from the sun, once, instead of several times in every pixel.
        void Paint()
        {
            Vector3 flat = G.Norm(new Vector3(sun.x, 0, sun.z)); Shader.SetGlobalVector("_SunFlat", new Vector4(flat.x, flat.z, 0, 0));
            Vector3 C(int i) => new Vector3(_now[i].x, _now[i].y, _now[i].z);
            Vector3 far = C(3), near = C(4), midFar = C(5), midNear = C(6), top = C(7);
            for (int row = 0; row < LH; row++)
            {
                float y = row / (LH - 1f); y *= y; float a = G.Smooth(0f, 0.17f, y), b = G.Smooth(0.07f, 0.62f, y);
                for (int col = 0; col < LW; col++)
                {
                    float s = col / (LW - 1f); Vector3 low = Vector3.Lerp(far, near, s * s * s), mid = Vector3.Lerp(midFar, midNear, s * s), c = Vector3.Lerp(Vector3.Lerp(low, mid, a), top, b); int q = (row * LW + col) * 4;
                    _paint[q] = Half(c.x); _paint[q + 1] = Half(c.y); _paint[q + 2] = Half(c.z); _paint[q + 3] = 15360;
                }
            }
            _look.SetPixelData(_paint, 0); _look.Apply(false, false);
        }

        /// The map in the corner of your eye is drawn from the same heights.
        public float RoofAt(float x, float z) => Height(x, z);
    }
}
