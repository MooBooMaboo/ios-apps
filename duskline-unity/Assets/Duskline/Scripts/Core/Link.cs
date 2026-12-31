using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace Duskline
{
    /// One moment of one player, as the others need it to draw them.
    public class Snap
    {
        public class Hand { public Vector3 at, touch; public Quaternion turn = Quaternion.identity; public float trigger, squeeze; public byte bits; }     // bits: 1 seen, 2 holding, 4 touching
        public class Line { public LineState state; public Vector3 tip, normal; public float slack, tension, reel; public readonly List<Vector3> pivots = new List<Vector3>(); }
        public const int GROUND = 1, FLIP = 2, VAULT = 4, KINDS = 8, RUN = 32;      // flip kind in the two bits from 8 up

        public float t;                                                    // sender's clock, seconds
        public Vector3 pos, vel, head, wall;                               // wall: which way the one you hold or run on faces
        public Quaternion look = Quaternion.identity;
        public float yaw, stand = 1.65f, flip, air; public byte bits;
        public readonly Hand[] hands = { new Hand(), new Hand() };
        public readonly Line[] lines = { new Line(), new Line() };

        static void Put(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static void Put(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }

        public void Write(BinaryWriter w)
        {
            w.Write(t); Put(w, pos); Put(w, vel); Put(w, head); Put(w, look); Put(w, wall); w.Write(yaw); w.Write(stand); w.Write(flip); w.Write(air); w.Write(bits);
            foreach (Hand h in hands) { Put(w, h.at); Put(w, h.turn); Put(w, h.touch); w.Write(h.trigger); w.Write(h.squeeze); w.Write(h.bits); }
            foreach (Line l in lines)
            {
                w.Write((byte)l.state); if (l.state == LineState.Idle) continue;
                Put(w, l.tip); Put(w, l.normal); w.Write(l.slack); w.Write(l.tension); w.Write(l.reel);
                w.Write((byte)l.pivots.Count); foreach (Vector3 p in l.pivots) Put(w, p);
            }
        }

        /// Throws when anything in it makes no sense.
        public void Read(BinaryReader r)
        {
            t = Wire.F(r, 1e7f); pos = Wire.V(r, 5000f); vel = Wire.V(r, 200f); head = Wire.V(r, 20f); look = Wire.Q(r); wall = Wire.V(r, 1.1f);
            yaw = Wire.F(r, 1e4f); stand = Mathf.Clamp(Wire.F(r, 10f), 1f, 2.3f); flip = Mathf.Clamp01(Wire.F(r, 10f)); air = Wire.F(r, 1e6f); bits = r.ReadByte();
            foreach (Hand h in hands) { h.at = Wire.V(r, 20f); h.turn = Wire.Q(r); h.touch = Wire.V(r, 5000f); h.trigger = Mathf.Clamp01(Wire.F(r, 10f)); h.squeeze = Mathf.Clamp01(Wire.F(r, 10f)); h.bits = r.ReadByte(); }
            foreach (Line l in lines)
            {
                l.pivots.Clear(); byte s = r.ReadByte(); if (s > (byte)LineState.Attached) throw new InvalidDataException("line");
                l.state = (LineState)s; if (l.state == LineState.Idle) continue;
                l.tip = Wire.V(r, 5000f); l.normal = Wire.V(r, 1.1f); l.slack = Mathf.Clamp(Wire.F(r, 1e5f), 0f, 200f); l.tension = Mathf.Clamp(Wire.F(r, 1e5f), 0f, T.MAX_TENSION); l.reel = Wire.F(r, 1e4f);
                Wire.Path(r, l.pivots); if (l.state == LineState.Attached && l.pivots.Count == 0) throw new InvalidDataException("line");
            }
        }
    }

    /// Reading what strangers send: nothing gets in that is not a sane number.
    static class Wire
    {
        public static float F(BinaryReader r, float most) { float f = r.ReadSingle(); if (!(f >= -most && f <= most)) throw new InvalidDataException("number"); return f; }      // false for NaN too
        public static Vector3 V(BinaryReader r, float most) => new Vector3(F(r, most), F(r, most), F(r, most));
        public static Quaternion Q(BinaryReader r)
        {
            float x = F(r, 1.1f), y = F(r, 1.1f), z = F(r, 1.1f), w = F(r, 1.1f), l = Mathf.Sqrt(x * x + y * y + z * z + w * w);
            if (l < 0.5f) throw new InvalidDataException("turn");
            return new Quaternion(x / l, y / l, z / l, w / l);
        }
        public static void Path(BinaryReader r, List<Vector3> into) { int n = r.ReadByte(); if (n > T.MAX_BENDS + 2) throw new InvalidDataException("path"); for (int k = 0; k < n; k++) into.Add(V(r, 5000f)); }
    }

    /// Playing together on one Wi-Fi: no account, no server. Everybody calls out once a second; whoever hears it answers,
    /// and from then on tells the other directly what they are doing.
    public class Link : IDisposable
    {
        public static readonly bool READY = false;                         // shortcut: playing together is written but untested, so it is off everywhere; true once its checks pass
        public const int PORT = 47811, PORTS = 4, FRIENDS = 3;             // several ports, so two copies can run on one PC
        const uint MAGIC = 0x31534B44;                                     // "DKS1": change it when the messages change
        const float RATE = 1f / 30f, DELAY = 0.1f, LOST = 5f;
        enum Say : byte { Hello, State, Web, Bye }

        public class Friend
        {
            public uint id; public IPEndPoint at; public float heard, skew;      // skew: their clock to ours
            public readonly List<Snap> snaps = new List<Snap>();                 // oldest first
            public double clock, rail; public bool timed;
        }

        public readonly uint me; public readonly List<Friend> friends = new List<Friend>();
        public bool On => _socket != null;
        Socket _socket; readonly byte[] _out = new byte[1400], _in = new byte[2048];
        readonly MemoryStream _outS, _inS; readonly BinaryWriter _w; readonly BinaryReader _r;
        readonly List<IPAddress> _everyone = new List<IPAddress>(); readonly List<Snap> _spare = new List<Snap>(); readonly List<ushort> _ids = new List<ushort>();
        float _hello, _state, _web, _look; int _turn, _seen = -1;
        readonly Strands _webs; readonly Movers _movers;

        public Link(Strands webs, Movers movers, uint id = 0)
        {
            _webs = webs; _movers = movers; me = id != 0 ? id : (uint)Guid.NewGuid().GetHashCode() | 1u;
            _outS = new MemoryStream(_out); _inS = new MemoryStream(_in); _w = new BinaryWriter(_outS); _r = new BinaryReader(_inS);
        }

        /// False when every port is taken or the network says no.
        public bool Open()
        {
            for (int k = 0; k < PORTS && _socket == null; k++)
            {
                var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
                try { s.IOControl(-1744830452, new byte[] { 0 }, null); } catch (Exception) { }          // Windows only: do not fail because somebody else hung up
                try { s.Bind(new IPEndPoint(IPAddress.Any, PORT + k)); _socket = s; } catch (SocketException) { s.Dispose(); }
            }
            _hello = _look = 0f;
            return On;
        }

        public void Dispose()
        {
            if (!On) return;
            Begin(Say.Bye); foreach (Friend f in friends) Send(f.at);
            _socket.Dispose(); _socket = null;
            foreach (Friend f in friends) _webs.Clear(f.id);
            friends.Clear();
        }

        /// Once a frame. mine: how you are right now.
        public void Tick(float now, float dt, Snap mine)
        {
            if (!On) return;
            Hear(now);
            for (int k = friends.Count - 1; k >= 0; k--) if (now - friends[k].heard > LOST) Drop(friends[k]);
            if ((_hello -= dt) <= 0f) { _hello = 1f; Call(dt); }
            if ((_state -= dt) <= 0f)
            {
                _state = Mathf.Max(_state + RATE, 0f); mine.t = now;
                if (friends.Count > 0) { Begin(Say.State); mine.Write(_w); Webs(); foreach (Friend f in friends) Send(f.at); }
            }
            if (_seen != _webs.version) { _seen = _webs.version; _turn = int.MaxValue; _web = 0f; }       // a new web goes out at once, then they take turns in case one got lost
            if ((_web -= dt) <= 0f && friends.Count > 0) { _web = 0.1f; TellWeb(); }
            // Everyone sees the same cars: the lowest number leads.
            Friend lead = null; foreach (Friend f in friends) if (f.timed && f.id < me && (lead == null || f.id < lead.id)) lead = f;
            if (lead != null) { lead.clock += dt; lead.rail += dt; _movers.Follow(lead.clock, lead.rail, dt); }
        }

        void Begin(Say what) { _outS.Position = 0; _w.Write(MAGIC); _w.Write((byte)what); _w.Write(me); }

        void Send(IPEndPoint to)
        {
            try { _socket.SendTo(_out, (int)_outS.Position, SocketFlags.None, to); }
            catch (SocketException) { }                                    // Wi-Fi hiccup: the next one is a thirtieth of a second away
        }

        void Webs()
        {
            _ids.Clear(); foreach (Strand s in _webs.all) if (s.owner == 0) _ids.Add((ushort)s.id);
            _w.Write(_movers.clock); _w.Write(_movers.rail.time); _w.Write((byte)_ids.Count); foreach (ushort id in _ids) _w.Write(id);
        }

        void TellWeb()
        {
            int mine = 0; foreach (Strand s in _webs.all) if (s.owner == 0) mine++;
            if (mine == 0) return;
            _turn = _turn >= mine ? mine - 1 : _turn; int k = 0;
            foreach (Strand s in _webs.all)
            {
                if (s.owner != 0 || k++ != _turn) continue;
                Begin(Say.Web); _w.Write((ushort)s.id); Put(s.n0); Put(s.n1); _w.Write((byte)s.at.Length); foreach (Vector3 p in s.at) Put(p);
                foreach (Friend f in friends) Send(f.at);
                break;
            }
            _turn = (_turn + 1) % mine;
        }
        void Put(Vector3 v) { _w.Write(v.x); _w.Write(v.y); _w.Write(v.z); }

        void Call(float dt)
        {
            if (friends.Count >= FRIENDS) return;
            if ((_look -= 1f) <= 0f) { _look = 15f; FindEveryone(); }
            Begin(Say.Hello);
            foreach (IPAddress a in _everyone) for (int k = 0; k < PORTS; k++) Send(new IPEndPoint(a, PORT + k));
        }

        /// The "everybody" address of every network this machine is on.
        void FindEveryone()
        {
            _everyone.Clear(); _everyone.Add(IPAddress.Loopback); _everyone.Add(IPAddress.Broadcast);
            try
            {
                foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation u in n.GetIPProperties().UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask == null) continue;
                        byte[] a = u.Address.GetAddressBytes(), m = u.IPv4Mask.GetAddressBytes(); if (m[0] == 0) continue;
                        for (int k = 0; k < 4; k++) a[k] |= (byte)~m[k];
                        var all = new IPAddress(a); if (!_everyone.Contains(all)) _everyone.Add(all);
                    }
                }
            }
            catch (Exception) { }                                          // not every headset says; the general address is in the list already
        }

        void Hear(float now)
        {
            for (int guard = 0; guard < 200; guard++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0); int n;
                try { if (_socket.Available <= 0) return; n = _socket.ReceiveFrom(_in, ref from); }
                catch (SocketException) { continue; }
                try { _inS.SetLength(n); _inS.Position = 0; Take((IPEndPoint)from, now); }
                catch (Exception e) when (e is IOException || e is InvalidDataException) { }              // cut short or nonsense
            }
        }

        void Take(IPEndPoint from, float now)
        {
            if (_r.ReadUInt32() != MAGIC) return;
            var what = (Say)_r.ReadByte(); uint id = _r.ReadUInt32(); if (id == me || id == 0) return;
            Friend f = friends.Find(q => q.id == id);
            if (what == Say.Bye) { if (f != null) Drop(f); return; }
            if (f == null)
            {
                if (friends.Count >= FRIENDS || what != Say.Hello) return;
                f = new Friend { id = id, at = from, heard = now }; friends.Add(f);
                Begin(Say.Hello); Send(from);                              // so they know you too
                return;
            }
            f.heard = now; if (!from.Address.Equals(IPAddress.Loopback) || IPAddress.IsLoopback(f.at.Address)) f.at = from;
            if (what == Say.State) State(f, now); else if (what == Say.Web) Web(f);
        }

        void State(Friend f, float now)
        {
            Snap s = Spare();
            try { s.Read(_r); f.clock = _r.ReadDouble(); f.rail = _r.ReadDouble(); }
            catch { _spare.Add(s); throw; }
            f.timed = f.clock >= 0 && f.clock < Movers.LOOP && f.rail >= 0 && f.rail < _movers.rail.period;
            float skew = now - s.t; bool first = f.snaps.Count == 0;
            if (!first && s.t <= f.snaps[f.snaps.Count - 1].t) { _spare.Add(s); return; }                 // late or twice
            // The quickest packet tells the truth about the clocks; let it drift up slowly in case they run apart.
            f.skew = first ? skew : Mathf.Min(f.skew + 0.0002f, skew);
            f.snaps.Add(s); if (f.snaps.Count > 12) { _spare.Add(f.snaps[0]); f.snaps.RemoveAt(0); }

            int n = _r.ReadByte(); if (n > T.WEBS) return;
            _ids.Clear(); for (int k = 0; k < n; k++) _ids.Add(_r.ReadUInt16());
            if (_webs.all.RemoveAll(q => q.owner == f.id && !_ids.Contains((ushort)q.id)) > 0) _webs.version++;
        }
        Snap Spare() { if (_spare.Count == 0) return new Snap(); Snap s = _spare[_spare.Count - 1]; _spare.RemoveAt(_spare.Count - 1); return s; }

        void Web(Friend f)
        {
            int id = _r.ReadUInt16(), have = 0;
            foreach (Strand q in _webs.all) if (q.owner == f.id) { if (q.id == id) return; have++; }
            if (have >= T.WEBS) return;
            var s = new Strand { id = id, owner = f.id, n0 = Wire.V(_r, 1.1f), n1 = Wire.V(_r, 1.1f) }; var at = new List<Vector3>(); Wire.Path(_r, at);
            if (at.Count < 2) return;
            s.at = at.ToArray(); _webs.all.Add(s); _webs.version++; _seen = _webs.version;
        }

        void Drop(Friend f) { friends.Remove(f); _webs.Clear(f.id); _seen = _webs.version; _spare.AddRange(f.snaps); f.snaps.Clear(); }

        /// The two moments around "a tenth of a second ago" and how far between them; that is long enough to hide a lost packet or two.
        public static bool Between(Friend f, float now, out Snap a, out Snap b, out float k)
        {
            a = b = null; k = 0f; int n = f.snaps.Count; if (n == 0) return false;
            float t = now - f.skew - DELAY; a = b = f.snaps[n - 1];
            if (t >= b.t) { k = Mathf.Min(t - b.t, 0.25f); return true; }                                 // nothing newer: k is seconds to carry on for
            for (int i = n - 2; i >= 0; i--)
            {
                a = f.snaps[i]; b = f.snaps[i + 1];
                if (t >= a.t) { k = (t - a.t) / Mathf.Max(b.t - a.t, 1e-4f); return true; }
            }
            b = a = f.snaps[0]; k = 0f; return true;
        }
    }
}
