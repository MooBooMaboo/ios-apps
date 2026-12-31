using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// The little hero beside the card of the tutorial. He makes the move you are asked for, over and over, until you have made it. You see him from behind, so his left is your left.
    public class Coach
    {
        // One word a beat: his left hand, his right hand, and what the rest of him does. A capital has a web out of it, and keeps hold of where that went.
        //   r low   g guard   o punch   h drawn back   x across   e across, open   u up   d down   t overhead   w at a crane   f at somebody   l at his legs   b back at the hip   s out wide   k behind   c palms together   z fists together
        //   v knees bent   ^ in the air   < > leaning   / running   | up a wall   ! along a wall   o head over heels
        // Not here: what has nothing to show for it but a button, and the real fights.
        public static readonly Dictionary<Skill, string> Moves = new Dictionary<Skill, string>
        {
            [Skill.Walk] = "br/ rb/ br/ rb/", [Skill.Jump] = "br/ rb/ bbv uu^ rr^ rr", [Skill.Climb] = "tr^ rt^ tr^ rt^", [Skill.Release] = "rW rW^ rW^ rb^ rr^ rr", [Skill.Other] = "rW^ rW^ rr^ Wr^ Wr^ rr^", [Skill.Kickoff] = "br/ rb/ br| rb| ss^ ss^ rr",
            [Skill.Climbing] = "br/ rb/ br| rb| br| rb|", [Skill.Zip] = "rw rW rW^ rB^ rB^ rr^", [Skill.Flip] = "bb uu^ rro rr", [Skill.Dive] = "rr^ kk^ kk^ kk^", [Skill.Roll] = "uu^ rr^ rro rrv rr", [Skill.Sling] = "ww WW BBv BBv ss^ rr^",
            [Skill.Trick] = "uu^ rro rro rr", [Skill.Run] = "br/ rb/ br! rb! br! rb!", [Skill.Tie] = "rf rF rF rF rr", [Skill.Perch] = "uu^ ssv ssv ssv", [Skill.Reel] = "rw rW rW^ rW^ rW^", [Skill.Glide] = "uu^ ss^ ss^ ss^",
            [Skill.Haul] = "br| rW| rB| Wr| Br|", [Skill.Flow] = "uu^ sso sso ss^", [Skill.Lock] = "br/ rb/ gg go go gg", [Skill.Kick] = "br/ rb/ ss^ ss^ gg", [Skill.Throw] = "rf rF rB rS rs gg", [Skill.Follow] = "gg go gg gh gx gg oo oo",
            [Skill.Star] = "gg gh gx gg go go", [Skill.Call] = "rf rF rF rr gg go", [Skill.Rise] = "gg gdv gu dd^ go^ og^", [Skill.Dodge] = "gg gg> gg gg< gg ggv", [Skill.Side] = "gg gs gs gg sg sg", [Skill.Wrap] = "rf rf rF rf rF rf rr",
            [Skill.Arms] = "rf rF rB rB rT rf rr", [Skill.Back] = "gg gg> gg> gh go gg", [Skill.Pass] = "gg go br/ og br/ go gg", [Skill.Hands] = "gg go gg fg gg go", [Skill.Round] = "gg gh gx gg hg xg", [Skill.Bent] = "gg gdv gu gg zz oo", [Skill.Next] = "gg gh gx gg br/ og",
        };

        public const string HANDS = "rgohxeudtwflbskcz", BODY = "v^<>/|!o"; const string FISTS = "gohxudzb";
        // Of the right hand, in the same order: right, up, ahead.
        static readonly Vector3[] At = { V(0.20f, 1.12f, 0.34f), V(0.17f, 1.42f, 0.22f), V(0.05f, 1.44f, 0.70f), V(0.66f, 1.42f, 0.10f), V(-0.24f, 1.42f, 0.50f), V(-0.30f, 1.20f, 0.45f), V(0.12f, 1.86f, 0.40f), V(0.20f, 0.88f, 0.34f), V(0.18f, 2.00f, 0.02f), V(0.22f, 1.74f, 0.52f), V(0.18f, 1.42f, 0.60f), V(0.18f, 1.16f, 0.58f), V(0.30f, 1.02f, -0.12f), V(0.80f, 1.44f, 0.04f), V(0.36f, 0.86f, -0.36f), V(0.05f, 1.32f, 0.52f), V(0.07f, 1.32f, 0.46f) };
        static Vector3 V(float x, float y, float ahead) => new Vector3(x, y, -ahead);

        const float BEAT = 0.42f, TURN = 0.85f, REST = 0.7f, SIZE = 0.27f;
        readonly Transform _spot, _holder; readonly Actor _who; readonly Swinger _ghost = new Swinger(new SolidWorld()); readonly Ctl[] _ctl = { new Ctl(), new Ctl() }; readonly LineView[] _lines = new LineView[2]; readonly Transform[] _dots = new Transform[2]; readonly Vector3[] _hook = new Vector3[2];
        Skill _now = (Skill)(-1); string[] _beats; int _n; float _t; Vector3 _head = new Vector3(0, 1.65f, 0);

        public Coach(Transform root)
        {
            _spot = new GameObject("Coach").transform; _spot.SetParent(root, false); _holder = new GameObject("Rig").transform; _holder.SetParent(_spot, false);
            _who = new Actor(_holder); _who.body.firstPerson = false; Mesh dot = new MeshKit().Ball(Vector3.zero, Vector3.one * 0.07f, Color.white, 10, 6).Done("Dot");
            foreach (SkinnedMeshRenderer r in _holder.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMesh = Light(r.sharedMesh);
            foreach (MeshFilter r in _holder.GetComponentsInChildren<MeshFilter>(true)) r.sharedMesh = Light(r.sharedMesh);
            for (int i = 0; i < 2; i++) { _lines[i] = new LineView(i, _holder); _ctl[i].live = true; _ctl[i].grip.o = Hand(i, 'r'); Material m = Looks.Make("Additive"); m.SetVector("_Tint", Looks.Accent(i)); _dots[i] = Looks.Put("Dot", _holder, dot, m).transform; }
        }

        /// The same mesh for somebody this small: corners in the same little cube become one, and what is flat then is left out.
        static Mesh Light(Mesh m)
        {
            if (m == null || !m.isReadable) return m;
            if (_light.TryGetValue(m, out Mesh l) && l != null) return l;
            float cube = m.bounds.size.magnitude > 1f ? 0.018f : 0.010f; Vector3[] v = m.vertices; int[] t = m.triangles, one = new int[v.Length]; var first = new Dictionary<(int, int, int), int>(); var left = new List<int>();
            for (int k = 0; k < v.Length; k++) { var c = (Mathf.RoundToInt(v[k].x / cube), Mathf.RoundToInt(v[k].y / cube), Mathf.RoundToInt(v[k].z / cube)); if (!first.TryGetValue(c, out one[k])) first[c] = one[k] = k; }
            for (int k = 0; k < t.Length; k += 3) { int a = one[t[k]], b = one[t[k + 1]], c = one[t[k + 2]]; if (a != b && b != c && a != c) { left.Add(a); left.Add(b); left.Add(c); } }
            l = Object.Instantiate(m); l.SetTriangles(left, 0, false); return _light[m] = l;
        }
        static readonly Dictionary<Mesh, Mesh> _light = new Dictionary<Mesh, Mesh>();

        public void Gone() { Object.Destroy(_spot.gameObject); }

        static Vector3 Hand(int i, char c) { Vector3 v = At[HANDS.IndexOf(char.ToLower(c))]; return i == 0 ? new Vector3(-v.x, v.y, v.z) : v; }

        /// at: where his feet go, and which way he looks. near: closer to your eyes and as much smaller, 1 beside the card. now: what you are asked for. on: you are not at it yourself.
        public void Update(float dt, in Xform at, float near, Skill now, bool on)
        {
            on &= Moves.ContainsKey(now); if (_spot.gameObject.activeSelf != on) _spot.gameObject.SetActive(on); if (!on) { _now = (Skill)(-1); return; }
            if (now != _now) { _now = now; _beats = Moves[now].Split(' '); _n = 0; _t = 0f; }
            _t += dt; string b = _beats[_n]; bool turn = b.IndexOf('o', 2) > 0; float all = turn ? TURN : BEAT + (_n == 0 ? REST : 0f);
            if (_t >= all) { _t = 0f; _n = (_n + 1) % _beats.Length; b = _beats[_n]; turn = b.IndexOf('o', 2) > 0; }
            bool Is(char c) => b.IndexOf(c, 2) > 0;

            Swinger g = _ghost; bool up = Is('^') || turn, wall = Is('|'), side = Is('!'), dive = b.StartsWith("kk"), run = Is('/') || wall || side; float ease = G.Ease(dt, 13f);
            g.vel = Vector3.Lerp(g.vel, new Vector3(0, 0, run ? -5f : 0f), ease); g.pos += g.vel * dt; g.pos.y = Mathf.Lerp(g.pos.y, up ? 0.45f : 0f, G.Ease(dt, 9f)); g.grounded = !up; g.airTime = up ? 0.5f : 0f;
            _who.Lean(wall ? G.Around(G.Right, 1.15f) : side ? G.Around(new Vector3(0, 0, 1f), 0.6f) : dive ? G.Around(G.Right, -1.35f) : Quaternion.identity, dt, 9f);
            _who.flip.on = turn; _who.flip.kind = FlipKind.Front; _who.flip.t = _who.flip.pose = turn ? Mathf.Clamp01(_t / TURN) : 0f;
            _head = Vector3.Lerp(_head, new Vector3(Is('<') ? -0.5f : Is('>') ? 0.5f : 0f, Is('v') ? 1.10f : Is('<') || Is('>') ? 1.48f : 1.65f, 0f), ease);

            for (int i = 0; i < 2; i++)
            {
                Ctl c = _ctl[i]; char p = b[i]; bool web = char.IsUpper(p); SwingLine l = g.lines[i]; Vector3 to = Hand(i, p) + _head - new Vector3(0, 1.65f, 0);
                c.grip.o = Vector3.Lerp(c.grip.o, to, G.Ease(dt, 15f)); c.fist = FISTS.IndexOf(p) >= 0; c.trigger = web ? 1f : 0f;
                Vector3 arm = G.Norm(c.grip.o - _head - new Vector3(i == 0 ? -0.18f : 0.18f, -0.24f, 0f)); c.grip.b = Desk.Orient(i, arm, Mathf.Abs(arm.y) > 0.8f ? new Vector3(0, 0, 1f) : G.Up);
                if (web && l.state != LineState.Attached)          // up at something, or straight ahead at somebody
                {
                    char w = char.ToLower(p); float x = i == 0 ? -1f : 1f; _hook[i] = w == 'w' || w == 't' ? V(0.30f * x, 2.75f, 1.15f) : V(0.26f * x, w == 'l' ? 0.25f : 1.25f, 1.45f); l.state = LineState.Attached; l.age = 0f; _who.hands[i].CatchLine(G.Norm(_hook[i] - c.grip.o));
                }
                if (!web && l.state != LineState.Idle) l.state = LineState.Idle;
                l.age += dt; l.pivots.Clear(); if (web) { Vector3 h = _hook[i] + new Vector3(g.pos.x, 0, g.pos.z); l.pivots.Add(h); l.tip = h; l.fixedLen = 0f; l.length = G.Dist(h, _who.Palm(i)); l.taut = true; l.tension = 1f; _dots[i].localPosition = U.Pos(h); }
                if (_dots[i].gameObject.activeSelf != web) _dots[i].gameObject.SetActive(web);
            }
            _holder.localPosition = U.Pos(new Vector3(-g.pos.x, 0, -g.pos.z)); U.PutLocal(_spot, at); _spot.localScale = Vector3.one * (SIZE * near);
            _who.Update(dt, g, new Xform(Basis.Identity, _head), _ctl, false); for (int i = 0; i < 2; i++) _lines[i].Update(dt, g.lines[i], _who, i);
        }
    }
}
