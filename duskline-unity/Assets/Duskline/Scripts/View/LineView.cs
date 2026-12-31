using UnityEngine;

namespace Duskline
{
    /// Draws one line: off the winch, through the fist once you have caught it, then out to every corner it bends
    /// round. Also the web it leaves on the wall, and the puff of dust when it does. World space, game axes.
    public class LineView
    {
        const int N = 72, HAND = 20;                    // samples; how many are spent between the winch and the fist
        readonly Mesh _strip; readonly GameObject _stripGo, _web, _ping, _dust; readonly Material _mat, _pingMat;
        readonly Vector3[] _pts = new Vector3[N], _v = new Vector3[N * 2], _n = new Vector3[N * 2]; readonly Vector2[] _uv = new Vector2[N * 2];
        readonly Vector3[] _ctl = new Vector3[HandView.THREAD.Length + 4];
        readonly Vector3[] _ends = new Vector3[64]; int _count;
        float _pingT = 1f, _gone = 1f, _time, _spin; Vector3 _last;
        readonly Vector3[] _chip = new Vector3[10], _chipV = new Vector3[10]; readonly Transform[] _chips = new Transform[10];

        public LineView(int side, Transform root)
        {
            Vector4 tint = Looks.Accent(side);
            _mat = Looks.Make("Line"); _mat.SetVector("_Accent", tint);
            _strip = new Mesh { name = "Line" }; _strip.MarkDynamic();
            var idx = new int[(N - 1) * 6];
            for (int i = 0; i < N; i++)
            {
                _uv[i * 2] = new Vector2(-1f, 0); _uv[i * 2 + 1] = new Vector2(1f, 0);
                if (i == N - 1) break;
                int k = i * 6, q = i * 2; idx[k] = q; idx[k + 1] = q + 1; idx[k + 2] = q + 2; idx[k + 3] = q + 1; idx[k + 4] = q + 3; idx[k + 5] = q + 2;
            }
            _strip.SetVertices(_v); _strip.SetNormals(_n); _strip.SetUVs(0, _uv); _strip.SetTriangles(idx, 0, false); Looks.Always(_strip);
            _stripGo = Looks.Put("Line", root, _strip, _mat);

            Color w = Color.white;
            Pack.Shapes("web").TryGetValue("Web", out Mesh web); _web = Looks.Put("Web", root, web, Looks.Make("Prop"));      // lit like the wall it is on, only whiter

            var ring = new MeshKit(); const int S = 28;
            for (int k = 0; k <= S; k++) { float a = k * G.Tau / S; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); ring.Vert(d * 0.90f, G.Up, w); ring.Vert(d, G.Up, w); }
            for (int k = 0; k < S; k++) { ring.Tri(k * 2, k * 2 + 1, k * 2 + 3); ring.Tri(k * 2, k * 2 + 3, k * 2 + 2); }
            _pingMat = Looks.Make("Additive"); _pingMat.SetVector("_Tint", tint);
            _ping = Looks.Put("Ping", root, ring.Done("Ping"), _pingMat);

            _dust = new GameObject("Chips"); _dust.transform.SetParent(root, false);
            Mesh chip = new MeshKit().Box(new Vector3(0.05f, 0.03f, 0.04f), Vector3.zero, new Color(0.62f, 0.52f, 0.50f)).Done("Chip"); Material pm = Looks.Make("Prop");
            for (int k = 0; k < _chips.Length; k++) _chips[k] = Looks.Put("Chip", _dust.transform, chip, pm).transform;
            _stripGo.SetActive(false); _web.SetActive(false); _ping.SetActive(false); _dust.SetActive(false);
        }

        readonly float[] _at = new float[N];            // how far along the line each sample sits, metres from the hand

        public static Quaternion Face(Vector3 n) => n.y > -0.999f ? G.Arc(G.Up, n) : G.Around(G.Right, Mathf.PI);

        public float size = 1f;                              // on a wall 1; on somebody smaller, and no bits of brick fly off him

        /// The web just hit here.
        public void Bite(Vector3 p, Vector3 n)
        {
            _pingT = 0f; _spin += 2.4f;                       // no two land the same way round
            _ping.transform.localPosition = U.Pos(p + n * 0.03f); _ping.transform.localRotation = U.Rot(Face(n));
            Vector3 a = G.Norm(G.Cross(n, Mathf.Abs(n.y) < 0.9f ? G.Up : G.Right)), b = G.Cross(n, a);
            for (int k = 0; k < _chip.Length; k++)
            {
                float t = k * 2.399f; Vector3 d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                _chip[k] = p + d * 0.10f + n * 0.05f; _chipV[k] = d * (1.2f + (k * 7 % 5) * 0.5f) + n * (1.5f + (k * 3 % 4) * 0.8f);
                _chips[k].localRotation = U.Rot(G.Around(d, t * 3f)); _chips[k].localScale = Vector3.one * (0.6f + (k * 5 % 7) * 0.18f);
            }
        }

        public void Update(float dt, SwingLine line, Actor who, int i)
        {
            HandView hand = who.hands[i];
            _time += dt;
            _pingT = Mathf.Min(1f, _pingT + dt * 1.6f); bool ping = _pingT < 1f;
            if (_ping.activeSelf != ping) { _ping.SetActive(ping); _dust.SetActive(ping && size >= 1f); }
            if (ping)
            {
                float q = Mathf.Min(1f, _pingT * 1.9f);
                _ping.transform.localScale = Vector3.one * ((0.3f + q * 1.5f) * size); _pingMat.SetFloat("_Level", (1f - q) * 1.1f);
                for (int k = 0; k < _chip.Length; k++) { _chipV[k].y -= 9.8f * dt; _chip[k] += _chipV[k] * dt; _chips[k].localPosition = U.Pos(_chip[k]); if (_pingT > 0.7f) _chips[k].localScale = _chips[k].localScale * Mathf.Exp(-dt * 12f); }
            }

            Vector3 nozzle = who.Nozzle(i), palm = who.Palm(i), from = Vector3.Lerp(nozzle, palm, Mathf.Clamp01(hand.held));
            float wob = 0f, sag = 0f; _count = 0;
            if (line.state == LineState.Flying) { _ends[_count++] = line.tip; wob = 1f; _gone = 0f; }
            else if (line.state == LineState.Attached)
            {
                for (int k = line.pivots.Count - 1; k >= 0 && _count < _ends.Length; k--) _ends[_count++] = line.pivots[k];
                float d = G.Dist(from, _ends[0]), slack = Mathf.Max(0f, line.FreeLength - d);
                sag = 0.35f * Mathf.Min(d * 0.35f, Mathf.Sqrt(0.375f * slack * d)); wob = Mathf.Exp(-line.age * 9f) * 0.6f; _gone = 0f;
            }
            else if (_gone < 1f)                        // let go: the tail whips home
            {
                _gone = Mathf.Min(1f, _gone + dt * 5f);
                _ends[_count++] = Vector3.Lerp(_last, from, _gone * _gone); wob = 0.7f; sag = _gone * 2f;
            }
            bool show = _count > 0 && _gone < 1f;
            if (_stripGo.activeSelf != show) _stripGo.SetActive(show);
            if (_web.activeSelf != show) _web.SetActive(show);
            if (line.state == LineState.Flying)             // a wad in the air
            {
                _web.transform.localPosition = U.Pos(line.tip); _web.transform.localRotation = U.Rot(Face(G.Norm(from - line.tip))); _web.transform.localScale = new Vector3(0.16f, 2.2f, 0.16f);
            }
            else if (line.state == LineState.Attached)      // bursts open on the wall, larger far off so that the threads still show
            {
                Vector3 at = line.pivots[0] - line.normal * T.PAD; float open = 1f - Mathf.Exp(-line.age * 22f) * Mathf.Cos(line.age * 34f);
                _web.transform.localPosition = U.Pos(at); _web.transform.localRotation = U.Rot(Face(line.normal) * G.Around(G.Up, _spin)); _web.transform.localScale = Vector3.one * (Mathf.Max(open, 0.1f) * Mathf.Min(1f + G.Dist(at, from) * 0.02f, 2f) * size);
            }
            else if (show) _web.transform.localScale *= 1f - _gone;                                             // let go: it shrivels
            if (!show) return;
            _last = _ends[_count - 1];

            // Through the hand: a smooth curve that swings from "straight off the winch" into the fist.
            Vector3 outw = G.Norm(_ends[0] - from); int c = 0;
            _ctl[c++] = nozzle - outw * 0.03f; _ctl[c++] = nozzle;
            for (int k = 0; k < HandView.THREAD.Length; k++) _ctl[c++] = Vector3.LerpUnclamped(nozzle + outw * (0.028f * (k + 1)), who.World(hand.at * hand.Side(HandView.THREAD[k])), hand.held);
            Vector3 exit = _ctl[c - 1] + G.Norm(_ends[0] - _ctl[c - 1]) * 0.06f;
            _ctl[c++] = exit; _ctl[c++] = exit + G.Norm(_ends[0] - exit) * 0.06f;
            int spans = c - 3;
            for (int s = 0; s <= HAND; s++)
            {
                float u = (float)s / HAND * spans; int k = Mathf.Min((int)u, spans - 1);
                _pts[s] = Curve(_ctl[k], _ctl[k + 1], _ctl[k + 2], _ctl[k + 3], u - k);
            }

            // Out to the city: samples crowd near the hand, where you can see them, and one sits on every corner, so the
            // line lies along a building and never cuts across it.
            float total = G.Dist(exit, _ends[0]); for (int k = 1; k < _count; k++) total += G.Dist(_ends[k], _ends[k - 1]);
            var n1 = new Vector3(-outw.z, 0, outw.x); n1 = n1.sqrMagnitude > 1e-4f ? G.Norm(n1) : G.Right; Vector3 n2 = G.Cross(outw, n1);
            int spare = N - 1 - HAND, turns = _count - 1, later = Mathf.Max(turns, Mathf.Min(turns * 6, spare / 2)), slot = HAND; Vector3 a = exit; float done = 0f;
            for (int leg = 0; leg < _count; leg++)
            {
                Vector3 b = _ends[leg]; float l = G.Dist(a, b); int n = leg == 0 ? spare - later : later / turns + (leg <= later % turns ? 1 : 0);
                for (int q = leg == 0 ? 0 : 1; q <= n; q++)
                {
                    float u = (float)q / n, f = leg == 0 ? u * u * 0.6f + u * 0.4f : u; Vector3 p = Vector3.Lerp(a, b, f);
                    if (leg == 0)
                    {
                        float env = 4f * f * (1f - f); p.y -= sag * env;
                        if (wob > 0.004f) { float ph = u * 30f - _time * 60f; p += (n1 * Mathf.Sin(ph) + n2 * Mathf.Cos(ph)) * (wob * env * Mathf.Min(0.9f, total * 0.016f)); }
                        // A loaded line hums.
                        float hum = G.Smooth(0.25f, 1f, line.tension / T.MAX_TENSION); if (hum > 0f) p += n1 * (Mathf.Sin(_time * 260f) * env * 0.010f * hum);
                    }
                    _pts[slot] = p; _at[slot++] = done + f * l;
                }
                done += l; a = b;
            }
            for (int s = 0; s < N; s++)
            {
                Vector3 t = U.Pos(G.Norm(_pts[Mathf.Min(s + 1, N - 1)] - _pts[Mathf.Max(s - 1, 0)])), p = U.Pos(_pts[s]); float share = s < HAND ? 0f : _at[s] / Mathf.Max(total, 0.01f);
                _v[s * 2] = _v[s * 2 + 1] = p; _n[s * 2] = _n[s * 2 + 1] = t; _uv[s * 2].y = _uv[s * 2 + 1].y = share;
            }
            _strip.SetVertices(_v); _strip.SetNormals(_n); _strip.SetUVs(0, _uv); Looks.Always(_strip);
            _mat.SetFloat("_Len", total); _mat.SetFloat("_Load", Mathf.Clamp01(line.tension / T.MAX_TENSION));
        }

        static Vector3 Curve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
            (p1 * 2f + (p2 - p0) * t + (p0 * 2f - p1 * 5f + p2 * 4f - p3) * (t * t) + (p1 * 3f - p0 - p2 * 3f + p3) * (t * t * t)) * 0.5f;
    }
}
