using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using Duskline; using UnityEngine;

namespace DusklineChecks
{
    public class Handed
    {
        const BindingFlags In = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        static readonly FieldInfo Next = typeof(Fight).GetField("_to", In), Coming = typeof(Fight).GetField("_comes", In), Owes = typeof(Fight).GetField("_owes", In), Spook = typeof(Foe).GetField("spookT", In);
        readonly Fight f; readonly Dictionary<Foe, (Vector3 l, Vector3 r)> _was = new Dictionary<Foe, (Vector3, Vector3)>(); readonly Dictionary<Foe, float> _loud = new Dictionary<Foe, float>(); readonly Dictionary<Foe, float> _due = new Dictionary<Foe, float>(); readonly HashSet<Foe> _acts = new HashSet<Foe>();
        public readonly Dictionary<string, int> whys = new Dictionary<string, int>(); readonly Dictionary<Foe, float> _walk = new Dictionary<Foe, float>(); Foe _to, _comes, _mark; int _beat; Vector3 _toward; float _t, _passed = -9; Foe _new; float _shown;
        public readonly List<float> angles = new List<float>(); public readonly List<int> before = new List<int>(); public int passes, coming, ready, calls, frames, noisy, crowd, started, flinched; public string say = ""; public string say2 = ""; readonly Dictionary<Foe, string> _moods = new Dictionary<Foe, string>(); readonly HashSet<Foe> _off = new HashSet<Foe>(); public int Off => _off.Count;
        public Func<string> last = () => ""; public Handed(Fight f) { this.f = f; }
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return MathF.Acos(Math.Clamp(G.Dot(G.Norm(a), G.Norm(b)), -1, 1)) * 57.3f; }

        public void Step(float dt)
        {
            _t += dt; Foe to = (Foe)Next.GetValue(f), comes = (Foe)Coming.GetValue(f); if (f.mark != null && f.mark.Up && f.mark.act == null) { _mark = f.mark; _toward = f.mark.Middle - f.head; }
            if (comes != null && comes != _comes) { _beat = f.beat; calls++; }
            if (to != null && to != _to && _mark != null && to != _mark && to != (Foe)Owes.GetValue(f))
            {
                passes++; if (to == comes || to == _comes) { coming++; before.Add(f.beat - _beat); }
                var own = new Basis(G.Up, to.yaw); bool up = Enumerable.Range(0, 2).All(k => to.body.p[Flesh.FIST + k].y - to.pos.y > 1.1f); if (up && G.Flat(to.Middle - f.head) < 3.2f) ready++; else say += $" {_t:0.0}: {(up ? "" : "hands low, ")}{G.Flat(to.Middle - f.head):0.0} m;"; angles.Add(Flat(_toward, to.Middle - f.head));
            }
            foreach (Foe e in f.foes)
            {
                if (e.act != null && _acts.Add(e)) foreach (Foe o in f.foes) if (o != e && o.Up && !o.heavy && !o.Attacking && o.act == null && o.bound <= 0 && o.stun <= 0 && o.rise >= 1 && o.react == React.None && G.Flat(o.Middle - e.Middle) < 2.4f) _due[o] = _t + 0.4f;
                if (e.act == null) _acts.Remove(e);
                if (_due.TryGetValue(e, out float by)) { if ((float)Spook.GetValue(e) > 0f) { started++; flinched++; _due.Remove(e); } else if (_t > by) { if (e.Up && !e.Attacking && e.act == null) { started++; say += $" {_t:0.0}: did not flinch, {e.mood} {e.react};"; } _due.Remove(e); } }
            }
            bool big = f.foes.Any(e => e.act != null || e.Attacking || e.mood == Mood.Air || e == f.mark && e.react != React.None); int loud = 0; foreach (Foe e in f.foes)
            {
                if (e.body == null) continue; var own = new Basis(G.Up, e.yaw); Vector3 at = e.body.Middle, l = own.Undo(e.body.p[Flesh.FIST] - at), r = own.Undo(e.body.p[Flesh.FIST + 1] - at); float fast = _was.TryGetValue(e, out var w) ? MathF.Max(G.Dist(l, w.l), G.Dist(r, w.r)) / dt : 0; _was[e] = (l, r);
                bool idle = e.Up && G.Flat(e.Middle - f.head) < 4.5f && !e.Attacking && e.mood == Mood.Fight && e.t > 0.4f && e.act == null && e != f.mark && e != to && e != comes && e.react == React.None && (float)Spook.GetValue(e) < -1f && e.rise >= 1 && e.bound <= 0 && e.stun <= 0 && e.opening == Opening.None && e.dazed <= 0; _loud.TryGetValue(e, out float n); n = idle && fast > 1.1f ? n + dt : MathF.Max(0, n - dt); _loud[e] = MathF.Min(n, 0.3f); if (idle && n > 0.1f) { loud++; string why = $"{((e.walked - (_walk.TryGetValue(e, out float wk) ? wk : e.walked)) / dt) switch { > 2.2f => "runs", > 0.7f => "walks", _ => "stands" }} {((float)typeof(Foe).GetField("says", In).GetValue(e) < 1.7f ? "talks" : "")} {(big ? "big" : "calm")} {(f.beat > 0 ? "string" : "none")}"; whys[why] = whys.TryGetValue(why, out int c) ? c + 1 : 1; } _walk[e] = e.walked;
            }
            foreach (Foe e in f.foes) { _moods.TryGetValue(e, out string m); string now = $"{e.mood}"; if (m == null || !m.EndsWith(now)) _moods[e] = $"{m} {_t:0.0} {G.Len(new Vector3(e.pos.x - f.head.x, 0, e.pos.z - f.head.z)):0.0}m {now}"; }
            foreach (Foe e in f.foes) if (!e.beaten && e.home - e.pos.y > 2f && _off.Add(e)) say2 += $" {_t:0.0}: man {e.id} with {e.health:0} left (moods{_moods[e]}; {last()});"; frames++; if (big && loud > 0) noisy++; if (loud > 1) crowd++; _to = to; _comes = comes ?? _comes;
        }
        public float Quiet => noisy * 100f / Math.Max(1, frames); public float Crowd => crowd * 100f / Math.Max(1, frames);
        public static void Sum(List<Handed> all, string name, Action<bool, string, string> Ok)
        {
            int n = all.Sum(h => h.passes), ready = all.Sum(h => h.ready), beside = all.Sum(h => h.started), jumped = all.Sum(h => h.flinched); var round = all.SelectMany(h => h.angles).ToList(); var early = all.SelectMany(h => h.before).Where(k => k >= 0).ToList(); int side = round.Count(a => a >= 38 && a <= 112); string say = string.Concat(all.Select(h => h.say));
            Ok(n > 0 && ready * 4 >= n * 3, $"{name}: when one goes down the next one stands there with his hands up", $"{ready} of {n}, {all.Sum(h => h.coming)} were on their way already{say}");
            Ok(early.Count > 0 && early.Average() >= 1.5, $"{name}: he starts in about two hits before that", $"hits before: {string.Join(" ", early)}");
            Ok(side * 4 >= n * 3, $"{name}: he comes from another side, 40 to 110 degrees round", $"{side} of {n}: {string.Join(" ", round.Select(a => a.ToString("0")))}");
            Ok(all.All(h => h.Off == 0), $"{name}: nobody is lost over the edge of the roof", $"{all.Sum(h => h.Off)}{string.Concat(all.Select(h => h.say2))}");
            Ok(jumped == beside, $"{name}: whoever stands beside a big move flinches", $"{jumped} of {beside}");
        }
        public string All() => $"{passes} hand-offs, {coming} to the man who was on his way, {ready} ready; hits he had: {string.Join(" ", before)}; degrees round: {string.Join(" ", angles.Select(a => a.ToString("0")))}; big moves beside {started}, flinched {flinched}; a second one waving {noisy * 100f / Math.Max(1, frames):0.0}%, two waving {crowd * 100f / Math.Max(1, frames):0.0}%{say}";
    }
}
