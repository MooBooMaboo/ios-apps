using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Your apartment: the inside, modelled and lit by Tools/build_home.py, and its glass.
    public class HomeView
    {
        readonly GameObject _inside, _panes;
        public bool shown { get; private set; } = true;

        public HomeView(City city, Transform root)
        {
            var pack = new Pack("home");
            Mesh mesh = pack.meshes["home"];
            // The file keeps one number a corner: 0 is a lampshade, otherwise how matt the surface is.
            var col = new List<Color>(); mesh.GetColors(col);
            for (int k = 0; k < col.Count; k++) col[k] = new Color(col[k].r < 0.05f ? 0f : 1f, 1f, 1f, Mathf.Clamp01(col[k].r));
            mesh.SetColors(col);
            Material m = Looks.Make("Home");
            m.SetTexture("_AlbedoTex", Resources.Load<Texture2D>("Textures/home_albedo"));
            m.SetTexture("_DayTex", Resources.Load<Texture2D>("Textures/home_day"));
            m.SetTexture("_LampTex", Resources.Load<Texture2D>("Textures/home_lamp"));
            _inside = Looks.Put("Apartment", root, mesh, m);

            var kit = new MeshKit();
            foreach (Box g in city.glass) kit.Span(g.lo, g.hi, Color.white);
            _panes = Looks.Put("Panes", root, kit.Done("Panes"), Looks.Make("Pane"));
        }

        /// The inside is only drawn from where you could see it: near, and on the side its windows face.
        public void Update(Vector3 eye)
        {
            Vector3 to = eye - (City.RoomLo + City.RoomHi) * 0.5f;
            bool see = to.sqrMagnitude < 140f * 140f && (eye.x < City.RoomLo.x || eye.z < City.RoomLo.z || G.Len(to) < 9f) && Sight.Sees(City.RoomLo, City.RoomHi);
            if (see == shown) return;
            shown = see; _inside.SetActive(see); _panes.SetActive(see);
        }
    }
}
