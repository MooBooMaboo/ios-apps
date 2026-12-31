using UnityEngine;

namespace Duskline
{
    /// What moves and shines at the docks: the lighthouse, the ferry that needs it, and the lamps in the warehouse.
    public class Harbour
    {
        readonly Transform _light, _ferry; readonly Vector3 _berth; readonly Movers _movers; float _off = -1f, _turn; bool _lit;
        const float AWAY = 760f;                                         // where the ferry is when you start

        public Harbour(City city, Transform root)
        {
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z); Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
            Material prop = Looks.Make("Prop"); _berth = city.berth; _movers = city.world.movers;
            Color lamp = C(1.0f, 0.72f, 0.42f, 0f), white = C(0.62f, 0.60f, 0.60f), navy = C(0.07f, 0.10f, 0.20f), dark = C(0.08f, 0.07f, 0.10f), red = C(0.45f, 0.06f, 0.06f);

            var k = new MeshKit(); foreach (Vector3 p in city.hanging) k.Bare().Rod(p + G.Up * 0.3f, p + G.Up * 7f, 0.02f, 0.02f, dark, 4, false).Tube(0.12f, 0.55f, 0.36f, p + G.Up * 0.12f, dark, 14, false).Disc(p, V(0, -1, 0), 0.5f, lamp, 14);
            Looks.Put("Warehouse lamps", root, k.Done("Warehouse lamps"), prop);

            // Two arms of light that go round, and the lamp itself. Each arm lies along its own y, so that it fades with length.
            _light = new GameObject("Lighthouse").transform; _light.SetParent(root, false); _light.localPosition = U.Pos(city.lantern);
            Material beam = Looks.Make("Additive"); beam.SetVector("_Tint", new Vector4(1f, 0.86f, 0.58f, 0)); beam.SetFloat("_Level", 0.16f); beam.SetFloat("_Fall", 0.011f);
            for (int s = -1; s < 2; s += 2) Looks.Put("Arm", _light, new MeshKit().Rod(V(0, 0.8f, 0), V(0, 380f, 0), 0.5f, 15f, Color.white, 14, false).Done("Arm"), beam).transform.localRotation = Quaternion.Euler(s * 88f, 0, 0);
            Looks.Put("Lamp", _light, new MeshKit().Bare().Ball(Vector3.zero, V(0.8f, 1.1f, 0.8f), C(1f, 0.9f, 0.7f, 0f)).Done("Lamp"), prop);
            var halo = new Mesh { name = "Halo" }; halo.SetVertices(new Vector3[4]); halo.SetColors(new[] { C(1f, 0.80f, 0.5f), C(1f, 0.80f, 0.5f), C(1f, 0.80f, 0.5f), C(1f, 0.80f, 0.5f) }); halo.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); halo.SetUVs(1, new[] { new Vector2(9, 0), new Vector2(9, 0), new Vector2(9, 0), new Vector2(9, 0) }); halo.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); Looks.Always(halo);
            Looks.Put("Halo", _light, halo, Looks.Make("Halo"));
            _light.gameObject.SetActive(false);

            // The ferry, bow towards +z. Its own middle, at the waterline.
            k = new MeshKit().Of(CityMesh.Metal); k.Span(V(-6.5f, -1.5f, -22f), V(6.5f, 3.2f, 16f), navy, 0.3f).Span(V(-6.55f, 2.5f, -22.05f), V(6.55f, 3.3f, 16.05f), white, 0.1f);
            for (int q = 1; q < 6; q++) k.Span(V(-6.5f + q * 1.1f, -1.5f, 16f + (q - 1) * 1.7f), V(6.5f - q * 1.1f, 3.3f + q * 0.16f, 16f + q * 1.7f), navy, 0.1f);
            k.Span(V(-5.8f, 3.3f, -19f), V(5.8f, 6.3f, 11f), white, 0.15f).Span(V(-5.0f, 6.3f, -14f), V(5.0f, 9.0f, 7f), white, 0.15f).Span(V(-4.0f, 9.0f, -1f), V(4.0f, 11.4f, 5.5f), white, 0.15f).Tube(1.0f, 1.2f, 4.2f, V(0, 11f, -8f), red, 14); k.Rod(V(0, 11.4f, 2f), V(0, 16.5f, 2f), 0.09f, 0.05f, dark, 6, false);
            k.Bare(); for (float z = -17.5f; z < 10f; z += 2.3f) foreach (float s in new[] { -1f, 1f }) { k.Box(V(0.06f, 1.2f, 1.6f), V(s * 5.82f, 5.0f, z), lamp); if (z > -13f && z < 6f) k.Box(V(0.06f, 1.0f, 1.6f), V(s * 5.02f, 7.8f, z), lamp); }
            for (float x = -4f; x < 4.6f; x += 2f) k.Box(V(1.5f, 1.2f, 0.06f), V(x, 5.0f, 11.03f), lamp); k.Box(V(7f, 1.1f, 0.06f), V(0, 10.3f, 5.53f), lamp).Ball(V(0, 16.6f, 2f), V(0.25f, 0.25f, 0.25f), C(1, 1, 1, 0f)).Ball(V(-6.4f, 4f, 15f), V(0.2f, 0.2f, 0.2f), C(0.1f, 1f, 0.3f, 0f)).Ball(V(6.4f, 4f, 15f), V(0.2f, 0.2f, 0.2f), C(1f, 0.1f, 0.1f, 0f));
            _ferry = Looks.Put("Ferry", root, k.Done("Ferry"), prop).transform; Sail(0f, 0f);
        }

        void Sail(float off, float time) { _ferry.localPosition = U.Pos(_berth + new Vector3(0, 0.12f * Mathf.Sin(time * 0.9f), -off)); _ferry.localRotation = Quaternion.Euler(0.5f * Mathf.Sin(time * 0.7f), 0, 0.8f * Mathf.Sin(time * 0.5f)); }

        /// lit: the lamp is on. far: how much of the way the ferry still has to creep in the dark, 1 to 0; less than 0: it is in.
        /// A new start: she is as far out as she should be, not where she was the last time.
        public void Restart() => _off = -1f;
        public void Update(float dt, float time, bool lit, float far)
        {
            if (lit != _lit) { _lit = lit; _light.gameObject.SetActive(lit); }
            if (lit) { _turn = Mathf.Repeat(_turn + 34f * dt, 360f); _light.localRotation = Quaternion.Euler(0, _turn, 0); }
            float to = far < 0f || lit ? 0f : 130f + (AWAY - 130f) * far;
            _off = _off < 0f || far < 0f || to > _off + 1f ? to : Mathf.MoveTowards(_off, to, Mathf.Clamp(_off * 0.35f, 1.5f, lit ? 26f : Mathf.Max(6f, (_off - to) * 0.1f)) * dt);       // with a light to steer by it comes straight in
            Sail(_off, time); Vector3 at = _berth - new Vector3(0, 0, _off), by = at - _movers.ferry;
            _movers.sails = _movers.afloat && dt > 0f && G.Len(by) < 2f ? by / dt : Vector3.zero; _movers.ferry = at; _movers.afloat = true;          // you can stand on it, and web it
        }
    }
}
