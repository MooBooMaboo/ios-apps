using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// A web left behind: stuck down at both ends and lying round every corner in between.
    /// Hang from it, slide down it, or string it round a building.
    public class Strand
    {
        public int id;
        public uint owner;                               // 0 = you, otherwise the friend who left it
        public Vector3[] at;                             // end, corners, end
        public Vector3 n0, n1;                           // which way the walls under its ends face
    }

    /// Every web left behind in this city, yours and your friends'.
    public class Strands
    {
        public readonly List<Strand> all = new List<Strand>();
        public int version;                              // goes up with every change, so views and friends notice
        int _next;
        readonly SwingLine _way;

        public Strands(SolidWorld w) { _way = new SwingLine(w); }

        /// Ties a web along this path and on to its last point, round whatever is in between. Null if there is no way there.
        public Strand Tie(List<Vector3> path, List<Vector3> back, Vector3 n0, Vector3 n1)
        {
            _way.Lay(path); _way.events.Clear();
            Vector3 to = back[back.Count - 1];
            for (int guard = 0; guard < 12 && _way.Blocked(_way.Pivot, to); guard++) if (!_way.Wrap(to)) return null;
            if (_way.Blocked(_way.Pivot, to)) return null;
            var at = new List<Vector3>(_way.pivots);
            for (int k = back.Count - 1; k >= 0; k--) if (G.Dist2(at[at.Count - 1], back[k]) > 0.0004f) at.Add(back[k]);
            float length = 0f; for (int k = 1; k < at.Count; k++) length += G.Dist(at[k], at[k - 1]);
            if (length < 1f || at.Count > T.MAX_BENDS + 2) return null;
            var s = new Strand { id = _next = _next % 60000 + 1, at = at.ToArray(), n0 = n0, n1 = n1 };
            int mine = 0; foreach (Strand q in all) if (q.owner == 0) mine++;
            if (mine >= T.WEBS) all.RemoveAt(all.FindIndex(q => q.owner == 0));
            all.Add(s); version++;
            return s;
        }

        public void Clear(uint owner) { if (all.RemoveAll(q => q.owner == owner) > 0) version++; }

        /// The nearest web to a hand: which stretch of it, and where on that.
        public Strand Near(Vector3 hand, float reach, out int leg, out Vector3 on)
        {
            Strand best = null; float d2 = reach * reach; leg = 0; on = Vector3.zero;
            foreach (Strand s in all)
                for (int k = 1; k < s.at.Length; k++)
                {
                    Vector3 p = G.OnSegment(hand, s.at[k - 1], s.at[k]); float q = G.Dist2(p, hand);
                    if (q < d2) { d2 = q; best = s; leg = k - 1; on = p; }
                }
            return best;
        }
    }

    /// What your arms say when no line is out. Everything is measured from the eyes, so turning round changes nothing.
    public static class Arms
    {
        /// Down at your sides: dive. Out wide: glide, and lean by holding one hand higher.
        public static void InAir(Vector3 head, Vector3 left, Vector3 right, float stand, out float dive, out float glide, out float bank)
        {
            float k = 1.65f / Mathf.Max(stand, 1f); Vector3 a = (left - head) * k, b = (right - head) * k;
            float low = -Mathf.Max(a.y, b.y), out_ = Mathf.Max(G.Flat(a), G.Flat(b)), span = G.Flat(a - b);
            dive = G.Smooth(0.60f, 0.74f, low) * (1f - G.Smooth(0.34f, 0.50f, out_));
            glide = G.Smooth(1.05f, 1.35f, span) * (1f - G.Smooth(0.45f, 0.65f, -Mathf.Min(a.y, b.y) - Mathf.Abs(a.y - b.y) * 0.5f));
            bank = Mathf.Clamp((a.y - b.y) / Mathf.Max(span, 0.5f) / 0.5f, -1f, 1f);
        }

        /// How well two arms pump: both moving, opposite ways.
        public static float Pump(Vector3 a, Vector3 b)
        {
            float la = G.Len(a), lb = G.Len(b);
            return la < 0.3f || lb < 0.3f ? 0f : G.Smooth(0.1f, 0.7f, -G.Dot(a, b) / (la * lb)) * G.Smooth(0.9f, 2f, Mathf.Min(la, lb));
        }
    }
}
