using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Every sound is synthesised by Tools/build_audio.py. This plays them, puts them where they happen, and keeps
    /// the wind honest. Lives on the listener.
    public class Sound
    {
        public bool music = true;
        readonly Dictionary<string, AudioClip> _clip = new Dictionary<string, AudioClip>();
        readonly AudioSource[] _here = new AudioSource[14], _there = new AudioSource[10];
        readonly Dictionary<string, AudioSource> _loop = new Dictionary<string, AudioSource>();
        readonly Dictionary<string, int> _take = new Dictionary<string, int>();
        readonly City.Rng _r = new City.Rng(77);
        int _next, _nextThere; float _energy; readonly float[] _doors = { 1f, 1f };

        public Sound(Transform ear, Transform world)
        {
            for (int i = 0; i < _here.Length; i++) _here[i] = Source(ear, "Sound", false);
            for (int i = 0; i < _there.Length; i++) _there[i] = Source(world, "Sound in the world", true);
            foreach (string f in new[] { "wind", "hiss", "city", "winch", "winch2", "strain", "sing", "scrape", "music_pad", "music_pluck" }) Loop(ear, f, f.TrimEnd('2'), false);
            for (int i = 0; i < 2; i++) { AudioSource s = Loop(world, "train" + i, "train", true); s.minDistance = 9f; s.maxDistance = 190f; s.volume = 0.8f; }
            _loop["winch"].panStereo = -0.45f; _loop["winch2"].panStereo = 0.45f;
        }

        static AudioSource Source(Transform on, string name, bool space)
        {
            var go = new GameObject(name); go.transform.SetParent(on, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.dopplerLevel = space ? 0.6f : 0f; s.spatialBlend = space ? 1f : 0f; s.bypassReverbZones = true;
            if (space) { s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 7f; s.maxDistance = 220f; }
            return s;
        }

        AudioSource Loop(Transform on, string name, string clip, bool space)
        {
            AudioSource s = Source(on, "Loop " + name, space);
            s.clip = Clip(clip); s.loop = true; s.volume = 0f; s.priority = 32;
            s.Play();
            return _loop[name] = s;
        }

        AudioClip Clip(string f)
        {
            if (!_clip.TryGetValue(f, out AudioClip c)) { _clip[f] = c = Resources.Load<AudioClip>("Sounds/" + f); if (c == null) Debug.LogWarning("Duskline: no sound called " + f); }
            return c;
        }

        /// fire, attach, release and step come in several takes: never the same one twice running.
        AudioClip Take(string what)
        {
            int n = what == "step" ? 4 : what == "fire" || what == "attach" || what == "release" ? 3 : 0;
            if (n == 0) return Clip(what);
            _take.TryGetValue(what, out int k); k = (k + 1 + (int)(_r.Next() * (n - 1))) % n; _take[what] = k;
            return Clip(what + k);
        }

        float Wobble(string what) => what.StartsWith("gate") || what == "finish" || what == "doors" ? 1f : 0.97f + 0.06f * (float)_r.Next();

        public void Play(string what, float level = 1f, float pan = 0f, float pitch = 1f)
        {
            if (level <= 0.003f) return;
            AudioSource s = _here[_next]; _next = (_next + 1) % _here.Length;
            s.clip = Take(what); s.volume = Mathf.Min(level, 1f); s.pitch = pitch * Wobble(what); s.panStereo = pan;
            s.Play();
        }

        /// Out in the city. Game space. The further away, the later you hear it.
        public void PlayAt(string what, Vector3 at, float level, float far = 0f, float pitch = 1f)
        {
            AudioSource s = _there[_nextThere]; _nextThere = (_nextThere + 1) % _there.Length;
            s.transform.position = U.Pos(at);
            s.clip = Take(what); s.volume = Mathf.Min(level, 1f); s.pitch = pitch * Wobble(what);
            s.PlayDelayed(Mathf.Min(far / 340f, 0.4f));
        }

        void To(string f, float level, float dt, float pitch = 0f, float k = 12f)
        {
            AudioSource s = _loop[f]; float q = G.Ease(dt, k);
            s.volume = Mathf.Lerp(s.volume, level, q);
            if (pitch > 0f) s.pitch = Mathf.Lerp(s.pitch, Mathf.Clamp(pitch, 0.3f, 3f), q);
        }

        public void Update(float dt, Swinger sw, float speed, float height, bool quiet)
        {
            float v = Mathf.Min(1f, speed / 48f), near = sw.wallNear;
            To("wind", v * v * 1.0f + near * v * 0.3f, dt, 0.55f + v * 1.1f + near * 0.5f);
            To("hiss", v * v * v * 0.35f, dt, 0.8f + v * 0.5f);
            To("city", 0.30f * Mathf.Exp(-Mathf.Max(height, 0f) * 0.012f) + 0.05f, dt);
            float load = 0f, sing = 0f;
            for (int i = 0; i < 2; i++)
            {
                SwingLine l = sw.lines[i]; bool on = l.state == LineState.Attached && !quiet;
                float r = on ? Mathf.Min(1f, (l.reel + l.yank * 3f) / T.REEL_SPEED) : 0f; if (on && l.slip) r = Mathf.Max(r, 0.5f);
                To(i == 0 ? "winch" : "winch2", r * 0.34f, dt, 0.7f + r * 1.1f + l.tension * 0.004f, 26f);
                if (!on) continue;
                load = Mathf.Max(load, l.tension / T.MAX_TENSION);
                if (l.taut) sing = Mathf.Max(sing, G.Smooth(9f, 30f, speed));
            }
            To("strain", G.Smooth(0.25f, 1f, load) * 0.42f, dt, 0.75f + load * 0.7f, 18f);
            To("sing", sing * 0.16f, dt, 0.65f + v * 0.9f + load * 0.35f, 7f);
            To("scrape", quiet ? 0f : Mathf.Clamp01(G.Len(sw.skid) > 0f ? speed / 14f : sw.grounded ? (G.Flat(sw.vel - sw.groundVel) - T.RUN_SPEED * 1.1f) / 14f : 0f) * 0.5f, dt, 0.7f + v, 20f);
            _energy = Mathf.Lerp(_energy, v, G.Ease(dt, 0.35f));
            To("music_pad", music ? 0.34f : 0f, dt, 0f, 2f);
            To("music_pluck", music ? 0.05f + 0.42f * G.Smooth(0.08f, 0.6f, _energy) : 0f, dt, 0f, 2f);

            Movers m = sw.world.movers;
            for (int i = 0; i < 2; i++)
            {
                AudioSource s = _loop["train" + i]; float pace = Mathf.Abs(m.rail.v[i]) / Movers.Rail.SPEED;
                s.transform.position = U.Pos(m.Origin(Movers.TRAIN + i * Movers.Rail.CARS + 1));
                s.volume = 0.05f + 0.85f * G.Smooth(0f, 0.6f, pace); s.pitch = 0.55f + 0.5f * pace;
                float d = m.rail.doors[i]; if ((d > 0.02f && _doors[i] <= 0.02f) || (d < 0.98f && _doors[i] >= 0.98f)) PlayAt("doors", m.Origin(Movers.TRAIN + i * Movers.Rail.CARS + 1), 0.7f);
                _doors[i] = d;
            }
            if (m.honked) { m.honked = false; PlayAt(_r.Next() < 0.6 ? "horn0" : "horn1", m.honk, 0.8f); }
        }
    }
}
