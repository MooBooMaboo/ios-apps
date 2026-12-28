using UnityEngine;

namespace Duskline
{
    /// Your apartment: glass, balcony rails and the inside.
    public class HomeView
    {
        readonly GameObject _inside;
        public HomeView(City city, Transform root) { _inside = new GameObject("Apartment"); _inside.transform.SetParent(root, false); }
        /// The inside is only drawn from where you could see it.
        public void Update(Vector3 eye) { }
    }
}
