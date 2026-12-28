using UnityEngine;

namespace Duskline
{
    /// Game space is right-handed: +X right, +Y up, -Z forwards. Unity is left-handed, so everything the
    /// game computes crosses over in one place: U.Pos and U.Rot flip Z on the way to a Transform.
    public static class U
    {
        public static Vector3 Pos(Vector3 g) => new Vector3(g.x, g.y, -g.z);
        public static Quaternion Rot(Quaternion g) => new Quaternion(-g.x, -g.y, g.z, g.w);
        public static Quaternion Rot(in Basis b) => Rot(b.Quat());

        public static void Put(Transform t, in Xform x) { t.SetPositionAndRotation(Pos(x.o), Rot(x.b)); }
        public static void PutLocal(Transform t, in Xform x) { t.localPosition = Pos(x.o); t.localRotation = Rot(x.b); }
        /// And back again, for poses that come from the headset.
        public static Xform From(Vector3 p, Quaternion q) => new Xform(new Basis(Rot(q)), Pos(p));
    }
}
