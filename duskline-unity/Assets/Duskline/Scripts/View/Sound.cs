using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Every sound is synthesised by Tools/build_audio.py. This plays them, puts them where they happen, and keeps
    /// the wind honest. Lives on the listener.
    public class Sound
    {
        public bool music = true, roam;                       // roam: out on your own, no route and no fight
        readonly Dictionary<string, AudioClip> _clip = new Dictionary<string, AudioClip>();
        readonly AudioSource[] _here = new AudioSource[14], _there = new AudioSource[10];
        readonly Dictionary<string, AudioSource> _loop = new Dictionary<string, AudioSource>();
        readonly Dictionary<string, int> _take = new Dictionary<string, int>();
        readonly City.Rng _r = new City.Rng(77);
        /// Your own music, if Resources/OwnMusic has any: roam_intro plays once, then roam_loop goes round and round. With it here the built-in music never plays.
        readonly AudioSource _build, _round; float _still = 99f, _roamLevel; bool _roaming; int _heard;
        readonly bool _rope; bool Own => _build.clip != null && _round.clip != null; int _next, _nextThere; float _energy; readonly float[] _doors = { 1f, 1f };

        public Sound(Transform ear, Transform world)
        {
            for (int i = 0; i < _here.Length; i++) _here[i] = Source(ear, "Sound", false);
            for (int i = 0; i < _there.Length; i++) _there[i] = Source(world, "Sound in the world", true);
            foreach (string f in new[] { "wind", "hiss", "city", "winch", "winch2", "strain", "sing", "scrape", "music_pad", "music_pluck", "drone" }) Loop(ear, f, f.TrimEnd('2'), false);
            for (int i = 0; i < 2; i++) { AudioSource s = Loop(world, "train" + i, "train", true); s.minDistance = 9f; s.maxDistance = 190f; s.volume = 0.8f; }
            _build = Source(ear, "Roam build", false); _round = Source(ear, "Roam loop", false); _round.loop = true; _build.priority = _round.priority = 16;
            _build.clip = Resources.Load<AudioClip>("OwnMusic/roam_intro"); _round.clip = Resources.Load<AudioClip>("OwnMusic/roam_loop");
            _rope = Resources.Load<AudioClip>("OwnSounds/strain") != null; _loop["winch"].panStereo = -0.45f; _loop["winch2"].panStereo = 0.45f;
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
            if (!_clip.TryGetValue(f, out AudioClip c)) { c = Resources.Load<AudioClip>("OwnSounds/" + f); if (c == null) c = Resources.Load<AudioClip>("Sounds/" + f); _clip[f] = c; if (c == null) Debug.LogWarning("Duskline: no sound called " + f); }
            return c;
        }

        /// Some sounds come in several takes: never the same one twice running.
        AudioClip Take(string what)
        {
            int n = Takes(what); if (n == 0) return Clip(what == "wallstep" ? "step0" : what);
            _take.TryGetValue(what, out int k); k = (k + 1 + (int)(_r.Next() * (n - 1))) % n; _take[what] = k;
            return Clip(what + k);
        }

        /// Your own takes, if Resources/OwnSounds has any: punch0, punch1, ... for a fist, heavy0, ... for the big ones, fire0, ... for the web, wallstep0, ... for running on a wall. Else the game's.
        int Takes(string what)
        {
            if (_hits.TryGetValue(what, out int n)) return n;
            while (Resources.Load<AudioClip>("OwnSounds/" + what + n) != null) n++;
            if (n == 0) { n = what == "fire" ? 5 : what == "step" ? 4 : what == "punch" || what == "attach" || what == "release" || what == "zip" ? 3 : 0; if (what == "heavy") _clip[what] = Clip("kick"); }
            return _hits[what] = n;
        }
        readonly Dictionary<string, int> _hits = new Dictionary<string, int>();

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

        /// Out in the city there is no music until you swing. Stand about for a while and it fades; swing again and it goes on.
        /// Your own also plays all through routes and fights.
        void Roam(float dt, Swinger sw, bool quiet)
        {
            bool swing = !roam || (!sw.grounded && (sw.Hanging(0) || sw.Hanging(1)));
            if (swing) _still = 0f; else if (!quiet && (sw.grounded || sw.Holding)) _still += dt;
            bool on = music && (roam || Own) && (_roaming ? _still < STILL : swing);
            if (on != _roaming && Own && (on || _roamLevel <= 0.001f)) { if (on) From(_heard); else Halt(); }
            if (on || _roamLevel <= 0.001f) _roaming = on;
            _roamLevel = Mathf.MoveTowards(_roamLevel, on ? 1f : 0f, dt / (on ? 0.25f : 2.5f)); _build.volume = _round.volume = ROAM * _roamLevel * _roamLevel;
        }
        const float ROAM = 0.55f, STILL = 12f;

        /// On from this sample. The loop is booked to the sample on the sound card's own clock, so nobody hears the join.
        void From(int at)
        {
            int build = _build.clip.samples; double now = AudioSettings.dspTime + 0.05;
            if (at < build) { _build.timeSamples = at; _round.timeSamples = 0; _build.PlayScheduled(now); _round.PlayScheduled(now + (build - at) / (double)_build.clip.frequency); }
            else { _round.timeSamples = (at - build) % _round.clip.samples; _round.PlayScheduled(now); }
        }

        void Halt() { _heard = _build.isPlaying ? _build.timeSamples : _build.clip.samples + _round.timeSamples; _build.Stop(); _round.Stop(); }

        public float hum;                                     // how near a drone is, 0..1

        public void Update(float dt, Swinger sw, float speed, float height, bool quiet)
        {
            To("drone", quiet ? 0f : hum * 0.5f, dt, 0.9f + hum * 0.2f, 6f);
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
            To("strain", _rope ? G.Smooth(0.12f, 0.7f, load) * 0.85f : G.Smooth(0.25f, 1f, load) * 0.42f, dt, _rope ? 0.85f + load * 0.35f : 0.75f + load * 0.7f, 18f);      // your own creaks sooner: it is a rope
            To("sing", sing * 0.16f, dt, 0.65f + v * 0.9f + load * 0.35f, 7f);
            To("scrape", quiet ? 0f : Mathf.Clamp01(G.Len(sw.skid) > 0f ? speed / 14f : sw.grounded ? (G.Flat(sw.vel - sw.groundVel) - T.RUN_SPEED * 1.1f) / 14f : 0f) * 0.5f, dt, 0.7f + v, 20f);
            _energy = Mathf.Lerp(_energy, v, G.Ease(dt, 0.35f));
            Roam(dt, sw, quiet);
            bool synth = music && !Own && (!roam || _roaming);
            To("music_pad", synth ? 0.34f : 0f, dt, 0f, 2f);
            To("music_pluck", synth ? 0.05f + 0.42f * G.Smooth(0.08f, 0.6f, _energy) : 0f, dt, 0f, 2f);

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
