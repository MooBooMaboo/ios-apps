using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// The small stuff: aim marks, lasers, gates, wind and the shell for vignette and fades.
    public class Fx
    {
        public readonly Transform[] marks = new Transform[2], lasers = new Transform[2];
        readonly Material[] _markMat = new Material[2];
        readonly GameObject _wind, _shade; readonly Material _windMat, _shadeMat;
        readonly GameObject[] _gate = new GameObject[2];

        public Fx(Transform root)
        {
            for (int i = 0; i < 2; i++)
            {
                marks[i] = Point(root, Looks.Accent(i)); marks[i].gameObject.SetActive(false);
                _markMat[i] = marks[i].GetComponent<MeshRenderer>().sharedMaterial; _markMat[i].SetFloat("_Turn", i == 1 ? 0f : Mathf.PI / 3f);     // both hands on one spot still read as two marks
                Material lm = Looks.Make("Additive"); lm.SetVector("_Tint", new Vector4(1f, 1f, 1f, 0)); lm.SetFloat("_Level", 0.9f); lm.renderQueue = 3065;
                lasers[i] = Looks.Put("Laser", root, new MeshKit().Rod(new Vector3(0, -0.5f, 0), new Vector3(0, 0.5f, 0), 0.0014f, 0.0014f, Color.white, 6).Done("Laser", true), lm).transform; lasers[i].gameObject.SetActive(false);
            }
            var r = new City.Rng(5); const int C = 150; var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i < C; i++)
            {
                var v = new Vector3((float)r.Next(), (float)r.Next(), (float)r.Next()); int k = i * 4;
                for (int c = 0; c < 4; c++) { pos.Add(v); uv.Add(new Vector2(c % 2 == 0 ? -1f : 1f, c / 2)); }
                idx.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            var wm = new Mesh { name = "Wind" }; wm.SetVertices(pos); wm.SetUVs(0, uv); wm.SetTriangles(idx, 0); Looks.Always(wm);
            _windMat = Looks.Make("Wind"); _wind = Looks.Put("Wind", root, wm, _windMat); _wind.SetActive(false);
            _shadeMat = Looks.Make("Shade"); _shade = Looks.Put("Shade", root, new MeshKit().Ball(Vector3.zero, Vector3.one * 0.5f, Color.white, 24, 14).Done("Shade", true), _shadeMat);

            float rad = Routes.GATE_R - 1.4f;
            for (int k = 0; k < 2; k++)
            {
                _gate[k] = new GameObject("Gate"); _gate[k].transform.SetParent(root, false);
                var b = new MeshKit();
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * G.Tau;
                    b.at = new Xform(new Basis(G.Around(G.Back, -a)), new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * (rad * 0.93f));
                    b.Box(new Vector3(rad * 0.78f, 0.34f, 0.6f), Vector3.zero, new Color(1, 1, 1, i / 6f), 0.08f);
                }
                Material m = Looks.Make("Glow"); m.SetVector("_Tint", k == 0 ? new Vector4(1f, 0.54f, 0.10f, 0) : new Vector4(0.44f, 0.22f, 0.62f, 0)); m.SetFloat("_Ripple", k == 0 ? 0.7f : 0f);
                Looks.Put("Ring", _gate[k].transform, b.Done("Ring"), m);
                if (k == 0)
                {
                    Material bm = Looks.Make("Additive"); bm.SetVector("_Tint", new Vector4(1f, 0.70f, 0.20f, 0)); bm.SetFloat("_Level", 0.010f); bm.SetFloat("_Fall", 0.016f);
                    Looks.Put("Beam", _gate[k].transform, new MeshKit().Rod(new Vector3(0, -130, 0), new Vector3(0, 130, 0), 0.5f, 0.5f, Color.white, 8, false).Done("Beam"), bm).transform.localPosition = new Vector3(0, 130f + rad, 0);
                }
                _gate[k].SetActive(false);
            }
        }

        /// A mark that shows through buildings, always the same size to the eye.
        public static Transform Point(Transform root, Vector4 tint)
        {
            var q = new Mesh { name = "Mark" }; q.SetVertices(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) });
            q.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }); q.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); Looks.Always(q);
            Material m = Looks.Make("Marker"); m.SetVector("_Tint", tint); return Looks.Put("Mark", root, q, m).transform;
        }

        public void Mark(int i, bool on, Vector3 at, bool assisted)
        {
            GameObject g = marks[i].gameObject; if (g.activeSelf != on) g.SetActive(on);
            if (!on) return;
            marks[i].localPosition = U.Pos(at); _markMat[i].SetFloat("_Solid", assisted ? 0.25f : 1f);
        }

        /// From here to there, both in Unity space.
        public void Laser(int i, bool on, Vector3 a = default, Vector3 b = default)
        {
            GameObject g = lasers[i].gameObject; if (g.activeSelf != on) g.SetActive(on);
            if (!on) return;
            lasers[i].SetPositionAndRotation((a + b) * 0.5f, G.Arc(Vector3.up, (b - a).normalized)); lasers[i].localScale = new Vector3(1, G.Dist(a, b), 1);
        }

        public void Wind(Vector3 vel, float speed)
        {
            bool on = speed > 14f; if (_wind.activeSelf != on) _wind.SetActive(on);
            if (!on) return;
            _windMat.SetVector("_Vel", U.Pos(vel)); _windMat.SetFloat("_Level", Mathf.Clamp01((speed - 14f) / 26f));
        }

        public void Shade(Transform eye, float narrow, float fade)
        {
            bool on = fade > 0f || narrow > 0.01f; if (_shade.activeSelf != on) _shade.SetActive(on);
            if (!on) return;
            if (_shade.transform.parent != eye) { _shade.transform.SetParent(eye, false); }
            _shadeMat.SetFloat("_Narrow", narrow); _shadeMat.SetFloat("_Fade", fade);
        }

        /// The next two gates: hexagons of floating bars, the nearer one gold with a beam above it.
        public void Show(Run run)
        {
            for (int k = 0; k < 2; k++)
            {
                bool on = false; Vector3 p = Vector3.zero;
                if (run != null && !run.done) on = run.Gate(k, out p);
                _gate[k].SetActive(on);
                if (!on) continue;
                Vector3[] list = run.route.gates; int i = run.next + k;
                Vector3 prev = i > 0 ? list[i - 1] : p + new Vector3(0, 0, 1), next = i + 1 < list.Length ? list[i + 1] : p;
                _gate[k].transform.localPosition = U.Pos(p); _gate[k].transform.localRotation = U.Rot(new Basis(G.Up, Mathf.Atan2(next.x - prev.x, next.z - prev.z)));
            }
        }
    }
}
