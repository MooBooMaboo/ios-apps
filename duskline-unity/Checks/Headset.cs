// The whole game played through scripted controllers, the way the headset feeds it: dotnet run -c Release -- vr
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    /// Somebody with a headset on. Positions are what a person would say: right, up from the floor, forward, metres.
    public class Someone
    {
        public readonly Game g; public readonly Inputs i = new Inputs { headset = true };
        public Vector3 head = new Vector3(0, 1.65f, 0); public readonly Vector3[] hand = { Ready(0), Ready(1) }, aim = { Vector3.forward, Vector3.forward };
        public readonly bool[] trigger = new bool[2], grip = new bool[2]; public bool a, b, click; public Quaternion gaze = Quaternion.identity; public Vector2 left, right; public float hz = 72, tilt;          // tilt: how far the controller leans back in the fist, a real one about 65 degrees
        public static Vector3 Ready(int k) => new Vector3(k == 0 ? -0.22f : 0.22f, 1.15f, 0.35f);

        public Someone(Camera cam) { g = new Game(new GameObject("Duskline").transform, cam, i) { keep = false, buzz = (h, _, _) => { if (h < 0 || h > 1) throw new System.Exception($"a buzz in hand {h}"); } }; Go(0.3f); g.Measure(); }

        public void Go(float sec, Action<float> each = null)
        {
            for (int n = 0, all = (int)MathF.Round(sec * hz); n < all; n++)
            {
                each?.Invoke(n / hz);
                i.headPos = head; i.headRot = gaze; if (!i.headset) Desk();
                for (int k = 0; k < 2; k++)
                {
                    Quaternion q = Pictures.Facing(aim[k]);
                    i.pads[k] = new Pad { live = true, aims = true, thumb = true, pos = hand[k], rot = tilt == 0 ? q : q * Quaternion.Euler(-tilt, 0, 0), aimPos = hand[k], aimRot = q, trigger = trigger[k] ? 1 : 0, squeeze = grip[k] ? 1 : 0, a = k == 1 && a, b = k == 1 && b, click = k == 1 && click, stick = k == 0 ? left : right };
                }
                Graphics.Sent.Clear(); g.Tick(1 / hz);
            }
        }

        // The same person at a keyboard: the triggers are the mouse buttons, and they look where they point.
        public Vector3 look = Vector3.forward; static readonly System.Reflection.FieldInfo Yaw = Field("_lookYaw"), Pitch = Field("_lookPitch"); static System.Reflection.FieldInfo Field(string s) => typeof(Game).GetField(s, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        void Desk()
        {
            float yaw = MathF.Atan2(-look.x, look.z); Yaw.SetValue(g, yaw); Pitch.SetValue(g, MathF.Asin(Math.Clamp(look.y, -1, 1)));
            float c = MathF.Cos(yaw), s = MathF.Sin(yaw); i.walk = new Vector2(left.x * c + left.y * s, left.y * c - left.x * s); i.left = trigger[0]; i.right = trigger[1]; i.reel = grip[0] || grip[1]; i.space = a; i.slow = b; i.flow = click; i.spin = right;
        }

        /// Hands empty, arms relaxed, in the air or on the ground at this place, looking down the avenue.
        public Swinger Start(Vector3 at, Vector3 vel)
        {
            for (int k = 0; k < 2; k++) { hand[k] = Ready(k); aim[k] = Vector3.forward; trigger[k] = grip[k] = false; }
            a = b = click = false; left = right = Vector2.zero; gaze = Quaternion.identity; head = new Vector3(0, 1.65f, 0); g.yaw = 0; Go(0.1f);
            g.player.Teleport(at); Go(0.05f); g.player.Teleport(at); g.player.vel = vel; g.city.world.webs.Clear(0);
            return g.player;
        }
        /// Point a hand at a place in the city, game space.
        public void Point(int k, Vector3 at) { look = U.Pos(at - g.player.pos - G.Up * 1.55f).normalized; aim[k] = U.Pos(at - g.player.pos - U.Pos(hand[k])).normalized; }
        public void Press() { a = true; Go(0.1f); a = false; Go(0.1f); }
    }

    public static class Headset
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// Where the hero's ankles are drawn, from the middle of the rig.
        static IEnumerable<Vector3> Feet(Game g)
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            foreach (object f in (System.Collections.IEnumerable)typeof(BodyView).GetField("_feet", F).GetValue(g.who.body)) yield return (Vector3)f.GetType().GetField("ankle", F).GetValue(f);
        }

        /// Flips without end, free flow, and walls that are the floor.
        public static void Climb(Action<bool, string, string> Ok)
        {
            Resources.Root = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam); Game g = p.g; SolidWorld w = g.city.world; Swinger sw; float Tilt() => 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(g.who.pivot.localRotation.w))) * 57.3f;
            Vector3 open = g.city.starts[0].pos; for (int k = 0; k < 400; k++) { var q = V(k % 20 * 12 - 120, 300, k / 20 * 24 - 240); if (w.FloorBelow(q) < 1f) { open = q; break; } }

            // Hold B: round and round, and on your feet at the end.
            var bad = new List<string>();
            foreach (float hz in new[] { 72f, 120f }) foreach (float hold in new[] { 0.05f, 0.7f, 2.0f, 2.35f, 9f })
            {
                p.hz = hz; sw = p.Start(open, V(0, 0, -6)); p.Go(0.2f); p.b = true; int most = 0; float landed = -1, off = 0, stop = 0, up = 0; Quaternion was = g.who.pivot.localRotation; float jerk = 0, rate = 0;
                p.Go(9f, t => { p.b = t < hold; most = Math.Max(most, g.who.flip.inRow); Quaternion q = g.who.pivot.localRotation; float by = 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(Quaternion.Dot(q, was)))) * hz; if (t > hold - 0.3f && t < hold && by < 5 && hold > 1 && landed < 0 && hold < 8) stop++; was = q; rate = by; if (sw.grounded && landed < 0) { landed = t; off = Tilt(); } if (landed < 0) up = g.who.flip.on ? 0 : up + 1 / hz; });
                float want = hold > 8 ? 4 : hold / 0.75f; if (landed < 0 || off > 12 || most < MathF.Floor(want) || (hold < 0.1f && most != 1) || stop > 0) bad.Add($"{hz} Hz, held {hold}: {most} flips, landed at {landed:0.0} s turned {off:0} degrees, stood still {stop}");
            }
            Ok(bad.Count == 0, "hold B and you flip on and on, tap it for one, and you always come down on your feet", string.Join("; ", bad)); p.hz = 72;

            // Between the towers there is always room for one, however close the wall you fly at. At the edge of a roof there is not: that is a roll.
            Vector3 sheer = default, brink = default; bool Tall(Vector3 q) => w.FloorBelow(V(q.x, 300, q.z)) > 75; for (int k = 0; k < 4000 && (sheer == default || brink == default); k++)
            {
                var q = V(k % 80 * 3 - 120, 40, k / 80 * 7 - 170); if (w.Contains(q) || w.FloorBelow(q) > 1 || !w.Raycast(q, V(1, 0, 0), 14) || w.hitT < 8) continue; float d = w.hitT; var over = V(q.x + d + 1.5f, 300, q.z);
                if (Tall(over) && Tall(over + V(5, 0, 0)) && sheer == default) sheer = V(q.x + d - 5, 40, q.z);
                float top = w.FloorBelow(V(q.x + d + 3, 300, q.z)); if (brink == default && top > 45 && top < 75 && MathF.Abs(w.FloorBelow(V(q.x + d + 7, 300, q.z)) - top) < 0.1f) brink = V(q.x + d - 1.2f, top + 3.2f, q.z);
            }
            sw = p.Start(sheer, V(20, -3, 0)); p.Go(0.03f); p.a = true; p.Go(0.05f); bool spun = g.who.flip.on; p.a = false; g.who.Reset(); sw = p.Start(brink, V(9, -11, 0)); p.Go(0.03f); p.a = true; p.Go(0.05f); bool early = g.who.flip.on; p.a = false; g.who.Reset();
            Ok(sheer != default && brink != default && spun && !early, "a flip starts right in front of a tall wall, and not just before you land on the edge of a roof", $"at the wall {spun}, at the edge {early}, at {sheer} and {brink}");

            // Free flow.
            sw = p.Start(open, V(0, 0, -6)); p.Go(0.2f); p.click = true; p.Go(0.05f); p.click = false; p.Go(0.2f); float calm = Tilt(); p.right = V(0, 1, 0); p.Go(0.6f); float tipped = Tilt(); p.right = Vector2.zero; p.Go(0.6f); float a0 = Tilt(); p.Go(0.3f); float a1 = Tilt(), feet = 999; p.right = new Vector2(1, 0.3f);
            p.Go(9f, _ => { if (sw.grounded && feet > 900) { feet = Tilt(); p.right = Vector2.zero; } });
            Ok(calm < 5 && tipped > 90 && MathF.Abs(a1 - a0) < 4 && a0 > 60 && feet < 15, "click the right stick: it turns you any way you like, you stay as you are when you let go, and land on your feet", $"{calm:0}, {tipped:0}, then {a0:0} and {a1:0} degrees, landing {feet:0}");
            sw = p.Start(open, V(0, 0, -6)); p.Go(0.2f); p.click = true; p.Go(0.05f); p.click = false; p.right = V(0, 1, 0); p.Go(0.4f); p.right = Vector2.zero; p.click = true; p.Go(0.05f); p.click = false; p.Go(0.9f); Ok(Tilt() < 3, "click again and you are upright", $"{Tilt():0} degrees");

            // Straight up every kind of wall in the city, over whatever sticks out of it, and off the top.
            var rnd = new Random(3); bad.Clear(); int all = 0, rose = 0; float slowest = 99, clip = 99, lost = 0;
            foreach (float hz in new[] { 72f, 90f, 120f }) for (int n = 0; n < 40; n++)
            {
                p.hz = hz; Vector3 from = V(rnd.Next(-500, 500), rnd.Next(4, 60), rnd.Next(-500, 500)), way = new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 0, 1), V(0, 0, -1) }[rnd.Next(4)];
                if (w.Contains(from) || !w.Raycast(from, way, 40) || w.hitT < 8 || w.hitN.y != 0) { n--; continue; }
                Vector3 at = from + way * w.hitT; if (!w.Raycast(at - way * 3 + G.Up * 9, way, 4) || w.Raycast(at - way * 1.2f, G.Up, 9) || w.Raycast(at - way * 7, G.Up, 12)) { n--; continue; }
                float speed = 5 + rnd.Next(22); sw = p.Start(at - way * 7, way * speed + G.Up * 2); g.yaw = MathF.Atan2(-way.x, -way.z); p.left = V(0, 1, 0); all++;
                float top = 0, y0 = 0, t0 = -1, tilt = 0, went = 0; bool fell = false, out_ = false, down = false; Vector3 last = Vector3.zero, face = Vector3.zero;
                for (float t = 0; t < 12 && !out_; t += 1 / hz)
                {
                    bool was = sw.climbs; p.Go(1 / hz); if (t0 < 0 && sw.grounded) { down = true; break; }
                    if (sw.climbs) { if (t0 < 0) { t0 = t; y0 = sw.pos.y; } went = sw.pos.y - y0; if (t - t0 > 0.5f) { tilt = MathF.Max(tilt, MathF.Abs(Tilt() - 90)); Vector3 eye = g.who.World(g.head.o); if (w.Contains(eye)) lost++; clip = MathF.Min(clip, w.Raycast(eye, sw.wallRun * -1, 9) ? w.hitT : 9); slowest = MathF.Min(slowest, sw.vel.y); } }
                    else if (was) { out_ = true; fell = sw.vel.y < 10; last = sw.pos; }
                }
                if (down) { all--; n--; continue; }
                if (t0 < 0) bad.Add($"never got on at {at.x:0},{at.y:0},{at.z:0} way {way.x},{way.z} speed {speed}"); else if (!out_ && went < 60) bad.Add($"stuck after {went:0} m at {sw.pos.x:0},{sw.pos.y:0},{sw.pos.z:0} v {sw.vel.y:0}"); else if (fell) { string col = ""; for (float h = -2; h < 7; h += 1) col += w.Raycast(V(last.x, last.y + h, last.z), way, 9) ? $"{w.hitT:0.0} " : "- "; bad.Add($"fell off after {went:0} m at {last.x:0.0},{last.y:0.0},{last.z:0.0} way {way.x},{way.z} v {sw.vel} from {at} speed {speed}, wall by height {col}"); } else rose++; if (tilt > 12) bad.Add($"tilt off by {tilt:0}");
            }
            Ok(bad.Count <= all / 50 && lost == 0, "run at any wall and go straight up it, the wall your floor, and fly off the top", $"{rose} of {all}, never slower than {slowest:0.0} m/s, eyes {clip:0.00} m or more from it, {lost} frames inside a wall; {string.Join("; ", bad.Take(9))}"); p.hz = 72;

            // One tall wall to try the rest on.
            rnd = new Random(3); Vector3 foot = Vector3.zero; for (int k = 0; k < 4000 && foot == Vector3.zero; k++) { var q = V(rnd.Next(-500, 500), 12, rnd.Next(-500, 500)); if (w.Contains(q) || !w.Raycast(q, V(0, 0, -1), 30) || w.hitT < 7) continue; Vector3 e = q + V(0, 0, -w.hitT); bool flat = true; for (int y = 0; y < 62 && flat; y += 2) flat = w.Raycast(e + V(0, y, 1), V(0, 0, -1), 1.05f) && w.Raycast(e + V(3, y, 1), V(0, 0, -1), 1.05f) && w.Raycast(e + V(-3, y, 1), V(0, 0, -1), 1.05f) && w.Raycast(e + V(8, y, 1), V(0, 0, -1), 1.05f); if (flat) foot = e; }
            Swinger Up() { Swinger s = p.Start(foot + V(0, 0, 6), V(0, 2, -14)); p.left = V(0, 1, 0); p.Go(1.2f); return s; }
            sw = Up(); bool on = sw.climbs; float plain = sw.vel.y, best = 0; int hauls = 0; float y1 = sw.pos.y; p.Go(1.5f); float walked = sw.pos.y - y1;
            sw = Up(); y1 = sw.pos.y; float cycle = 0.7f; int stuck = 0;
            p.Go(1.5f, t => { for (int k = 0; k < 2; k++) { float u = (t + k * cycle / 2) % cycle / cycle; p.trigger[k] = u < 0.75f; p.grip[k] = k == 1; p.aim[k] = V(0, 0, 1); float pull = u < 0.3f ? 0 : u < 0.65f ? (u - 0.3f) / 0.35f : 1 - (u - 0.65f) / 0.35f; p.hand[k] = Someone.Ready(k) + V(0, 0.05f, 0.25f - 0.6f * pull); if (sw.lines[k].state == LineState.Attached) stuck++; } best = MathF.Max(best, sw.vel.y); }); float hauled = sw.pos.y - y1;
            Ok(on && plain > 10 && best > plain * 1.5f && hauled > walked * 1.35f && stuck > 20 && sw.climbs, "webs up the wall and a good pull, hand over hand, and you go much faster", $"{plain:0.0} m/s on foot and {walked:0} m in 1.5 s, {best:0.0} m/s pulling and {hauled:0} m, still on it {sw.climbs}");
            sw = Up(); p.trigger[0] = p.trigger[1] = false; for (int k = 0; k < 2; k++) p.hand[k] = Someone.Ready(k); p.a = true; bool flipped = false; p.Go(0.8f, _ => flipped |= g.who.flip.on); Ok(!sw.climbs && !flipped && Tilt() < 25, "jump off a wall and you just jump: no flip, and level again", $"flip {flipped}, tilted {Tilt():0}");
            sw = Up(); p.left = Vector2.zero; p.Go(1f); Ok(!sw.climbs, "let go of the stick and you come off it", $"{sw.vel}");
            sw = p.Start(foot + V(0, 0, 6), V(0, 2, -14)); p.left = V(1, 0.15f, 0); p.Go(0.8f); Ok(!sw.climbs, "but not when you only pass by one", "");
            sw = Up(); float wide = sw.pos.x; p.left = V(1, 0.4f, 0); p.Go(0.8f); Ok(sw.climbs && sw.pos.x - wide > 3, "on the wall the stick steers you as on the ground", $"{sw.pos.x - wide:0.0} m aside");
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            Resources.Root = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam); Game g = p.g; SolidWorld w = g.city.world;

            // A stretch of avenue with a wall on the right to work with.
            float z = 0, wall = 0;
            for (float at = 480; at > -400 && wall == 0; at -= 4)
            {
                float d = w.Raycast(V(0, 30, at), V(1, 0, 0), 30) ? w.hitT : 0; bool flat = d > 0;
                for (int k = 1; k <= 16 && flat; k++) for (int y = 14; y <= 46; y += 8) flat &= w.Raycast(V(0, y, at - k * 2), V(1, 0, 0), 30) && MathF.Abs(w.hitT - d) < 0.01f;
                if (flat && w.Raycast(V(0, 80, at - 30), V(1, 0, 0), 30)) { wall = d; z = at; }
            }

            // A: a web when you hold one, a jump when you do not.
            Swinger sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.Go(0.3f); p.Point(1, V(wall, 14, z - 8)); p.trigger[1] = true; p.Go(0.4f); bool on = sw.lines[1].state == LineState.Attached; float high = sw.pos.y;
            p.a = true; p.Go(0.4f, _ => high = MathF.Max(high, sw.pos.y)); bool left = w.webs.all.Count == 1 && sw.lines[1].state == LineState.Idle, still = high < 0.3f && !g.who.flip.on; p.a = false; p.trigger[1] = false; p.Go(0.3f, _ => high = MathF.Max(high, sw.pos.y));
            still &= high < 0.3f && !g.who.flip.on; p.a = true; p.Go(0.2f); bool jumped = sw.vel.y > 2; p.a = false; p.Go(1.5f);
            Ok(on && left && still && jumped, "A leaves your web behind and nothing else; without a web it jumps", $"attached {on}, left {left}, stayed down {still}, then jumped {jumped}");
            sw = p.Start(V(0, 50, z), V(0, 0, -10)); p.Point(1, V(wall, 70, z - 25)); p.trigger[1] = true; p.Go(0.5f); on = sw.lines[1].state == LineState.Attached; p.Press(); bool flipped = g.who.flip.on; p.trigger[1] = false; p.Go(0.2f); flipped |= g.who.flip.on; p.Press(); bool then = g.who.flip.on;
            Ok(on && flipped, "on a web in the air a tap of A flips you the moment you let go", $"line {on}, flipped {flipped}"); p.Go(1.2f);
            sw = p.Start(V(0, 50, z), V(0, 0, -10)); p.Point(1, V(wall, 70, z - 25)); p.Point(0, V(-wall, 16, z - 30)); p.trigger[1] = true; p.Go(0.5f); p.a = true; p.Go(0.5f); bool kept = w.webs.all.Count == 1; p.a = false; p.trigger[1] = false; p.Go(0.3f); Ok(kept && !g.who.flip.on, "and holding it leaves the web there instead", $"{w.webs.all.Count} webs");
            sw = p.Start(V(0, 120, z), V(0, 4, -10)); p.Go(0.2f); p.Press(); bool turning = g.who.flip.on; float most = 0; p.Go(0.7f, _ => most = MathF.Max(most, 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(g.who.pivot.localRotation.w))) * 57.3f)); Ok(turning && most > 120, "a flip takes your view round with it", $"flip {turning}, view turned {most:0} degrees");
            sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.Go(0.3f); p.b = true; p.Go(0.1f); p.b = false; p.Go(0.3f); sw.Teleport(V(0, 300, z)); float was = sw.vel.y; p.Go(0.5f); float slow = was - sw.vel.y; bool onNow = g.fight.tempo.on && !g.Paused; sw.Teleport(V(0, 0.02f, z)); p.Go(0.6f); p.b = true; p.Go(0.1f); p.b = false; p.Go(0.3f); sw.Teleport(V(0, 300, z)); was = sw.vel.y; p.Go(0.5f); float full = was - sw.vel.y;
            Ok(onNow && slow < full * 0.4f && full > 3, "B slows the world down and B again brings it back", $"falling gained {slow:0.0} m/s, then {full:0.0} m/s in half a second");

            // Every [button] in every text on screen is a button we have, on both.
            var odd = new List<string>(); int named = 0; string code = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Scripts");
            foreach (string file in Directory.GetFiles(code, "*.cs", SearchOption.AllDirectories)) foreach (string row in File.ReadAllLines(file)) if (!row.TrimStart().StartsWith("//"))
                foreach (System.Text.RegularExpressions.Match text in System.Text.RegularExpressions.Regex.Matches(row.Split(" // ")[0], "(?<!\\$)\"[^\"]*\"")) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text.Value, "\\[([a-z]+)\\]")) { named++; if (!Keys.Knows(m.Groups[1].Value)) odd.Add(m.Value); }
            Ok(named > 40 && odd.Count == 0, "every button named on screen is one you have", $"{named} named{(odd.Count > 0 ? ", unknown " + string.Join(" ", odd) : "")}");

            // Arms.
            sw = p.Start(V(0, 300, z), V(0, -4, -10)); p.Go(0.8f); float d0 = sw.dive, g0 = sw.glide;
            p.hand[0] = V(-0.75f, 1.4f, 0); p.hand[1] = V(0.75f, 1.4f, 0); p.Go(1); float g1 = sw.glide; p.hand[0] = V(-0.25f, 0.85f, 0); p.hand[1] = V(0.25f, 0.85f, 0); p.Go(1); float d1 = sw.dive, g2 = sw.glide;
            Ok(d0 < 0.05f && g0 < 0.05f && g1 > 0.8f && d1 > 0.8f && g2 < 0.2f, "real arms: wide glides, at your sides dives, ready hands do neither", $"ready {d0:0.0}/{g0:0.0}, wide {g1:0.0}, sides {d1:0.0}");

            // Pumping along the wall, then both hands off it.
            foreach (float hz in new[] { 72f, 90f, 120f })
            {
                p.hz = hz; sw = p.Start(V(wall - 0.9f, 30, z), V(1, 0, -13)); float ran = 0, t0 = 0, close = 9, far = 0;
                void Pump(float t) { float s = MathF.Sin(t * G.Tau * 2f) * 0.2f; p.hand[0] = Someone.Ready(0) + V(0, s * 0.4f, s); p.hand[1] = Someone.Ready(1) + V(0, -s * 0.4f, -s); }
                p.Go(1.6f, t => { Pump(t); if (sw.wallRun == Vector3.zero) return; ran += 1 / hz; if (ran > 0.4f) { float d = Feet(g).Min(f => wall - sw.pos.x - f.x); close = MathF.Min(close, d); far = MathF.Max(far, d); } }); t0 = ran;
                bool onWall = sw.wallRun != Vector3.zero; Vector3 n = sw.wallRun; p.Go(0.12f, t => { p.hand[0].x += 3.2f / hz; p.hand[1].x += 3.2f / hz; });
                Ok(t0 > 0.8f && onWall && G.Dot(sw.vel, n) > 5 && sw.vel.y > 3, $"pump your arms at {hz:0} Hz and you run on the wall; shove with both hands and you leap off it", $"ran {t0:0.0} s, then {G.Dot(sw.vel, n):0.0} m/s out, {sw.vel.y:0.0} up");
                Ok(close > 0.02f && far < 0.30f, "your feet reach the wall you run on and never go through it", $"nearest ankle {close * 100:0} to {far * 100:0} cm from it");
            }
            p.hz = 72;

            // Hang from a roof edge, crouch, let go.
            int roof = -1; for (int id = 0; id < w.lo.Count && roof < 0; id++) { Vector3 q = w.hi[id], o = w.lo[id]; if (q.y > 25 && q.y < 60 && q.x - o.x > 8 && q.z - o.z > 8 && !w.Raycast(V((o.x + q.x) / 2, q.y - 1, q.z + 1.2f), G.Down, 8) && !w.Contains(V((o.x + q.x) / 2, q.y - 1, q.z + 0.6f)) && w.FloorBelow(V((o.x + q.x) / 2, q.y + 3, q.z - 1)) == q.y) roof = id; }
            Vector3 e = V((w.lo[roof].x + w.hi[roof].x) / 2, w.hi[roof].y, w.hi[roof].z);
            sw = p.Start(e + V(0, -2.05f, 0.55f), Vector3.zero); for (int k = 0; k < 2; k++) { p.hand[k] = V(k == 0 ? -0.2f : 0.2f, 1.95f, 0.45f); p.grip[k] = true; }
            g.player.Teleport(e + V(0, -2.05f, 0.55f)); p.Go(0.5f); bool hung = sw.Holding; p.Go(0.3f, t => p.head = V(0, 1.65f - 0.65f * MathF.Min(t / 0.25f, 1), 0)); p.grip[0] = p.grip[1] = false; p.Go(1);
            Ok(hung && sw.grounded && MathF.Abs(sw.pos.y - e.y) < 0.2f, "hang from a roof edge and crouch: you perch on it with both hands free", $"hung {hung}, {sw.pos.y - e.y:0.00} m from the roof, on it {sw.grounded}");

            // Slingshot by really stepping back.
            sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.Go(0.2f); p.Point(0, V(-wall, 16, z - 30)); p.Point(1, V(wall, 16, z - 30)); p.trigger[0] = p.trigger[1] = true; p.Go(0.5f); on = sw.lines[0].state == LineState.Attached && sw.lines[1].state == LineState.Attached;
            p.Go(1, t => { p.head.z -= 1.3f / 72; for (int k = 0; k < 2; k++) p.hand[k].z -= 1.3f / 72; }); float drawn = sw.sling; p.trigger[0] = false; p.Go(0.05f); p.trigger[1] = false; p.Go(0.5f);
            Ok(on && drawn > 0.3f && -sw.vel.z > 8, "two webs, a real step back, let go: slingshot", $"drawn {drawn:0.00}, {-sw.vel.z:0.0} m/s");

            // One hard pull.
            sw = p.Start(V(0, 60, z), V(0, 0, -8)); p.Point(1, V(wall, 80, z - 50)); p.trigger[1] = true; p.Go(0.6f); on = sw.lines[1].state == LineState.Attached; float v0 = sw.vel.magnitude, zip = 0; Vector3 back = U.Pos(G.Norm(sw.pos - sw.lines[1].Pivot));
            p.Go(0.12f, _ => { p.hand[1] += back * (4.6f / 72); zip = MathF.Max(zip, sw.lines[1].zip); }); p.Go(0.3f, _ => zip = MathF.Max(zip, sw.lines[1].zip));
            Ok(on && zip > 0, "yank a web hard and you zip along it", $"{v0:0} to {sw.vel.magnitude:0} m/s");

            // Hands are never slowed down, the world is. The same arms on the same web must not fling you about.
            (float, float, int) Arm(bool slow, bool yank)
            {
                sw = p.Start(V(0, 60, z), V(0, 0, -8)); g.fight.tempo.left = 100; p.Point(1, V(wall, 80, z - 50)); p.trigger[1] = true; p.Go(slow ? 0.3f : 0.6f); if (slow) { p.b = true; p.Go(0.05f); p.b = false; p.Go(0.95f); } if (sw.lines[1].state != LineState.Attached) return (999, 999, -1); float v = sw.vel.magnitude, top = 0, jolt = 0; int zips = 0; float rate = slow ? 0.3f : 1f; bool zipping = false; Vector3 u = sw.vel, away = U.Pos(G.Norm(sw.pos - sw.lines[1].Pivot)), home = p.hand[1];
                p.Go(yank ? 0.45f / rate : 1.2f / rate, t => { p.hand[1] = home + away * (yank ? MathF.Min(t * 4.6f, 0.55f) : 0.16f - 0.16f * MathF.Cos(t * 18f)); g.fight.tempo.left = MathF.Max(g.fight.tempo.left, 40); top = MathF.Max(top, sw.vel.magnitude); jolt = MathF.Max(jolt, (sw.vel - u).magnitude); u = sw.vel; bool zip = sw.lines[1].zip > 0; if (zip && !zipping) zips++; zipping = zip; });
                if (slow) { p.b = true; p.Go(0.05f); p.b = false; p.Go(0.3f); } p.trigger[1] = false; return (top, jolt, zips);
            }
            var (t1, j1, z1) = Arm(false, false); var (t2, j2, z2) = Arm(true, false); Ok(t2 < t1 * 1.25f + 1 && j2 < j1 * 1.5f + 1, "pumping your arm on a web in slow motion gives no more than at full speed", $"at most {t1:0} m/s with jolts of {j1:0.0}; slow {t2:0} m/s, {j2:0.0}");
            (t1, j1, z1) = Arm(false, true); (t2, j2, z2) = Arm(true, true); Ok(z1 == 1 && z2 == 1 && t2 < t1 * 1.25f + 1, "one hard yank is one zip, in slow motion too", $"{z1} zip to {t1:0} m/s; slow {z2} to {t2:0} m/s");

            // Free roam: no music until you swing, it lasts while you do, and it goes on where it was.
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            AudioSource Own(string n) => (AudioSource)typeof(Sound).GetField(n, F).GetValue(g.sound); AudioSource build = Own("_build"), round = Own("_round");
            if (build.clip == null) Console.WriteLine("note  no music of your own in Resources/OwnMusic, so its rules were not checked");
            else
            {
                sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.Go(16); bool quiet = !build.isPlaying && !round.isPlaying;
                void Swing() { p.g.player.Teleport(V(0, 40, z)); p.g.player.vel = V(0, 0, -12); p.Go(0.05f); p.Point(1, V(wall, 62, z - 22)); p.trigger[1] = true; p.Go(1.2f); }
                Swing(); bool plays = build.isPlaying && round.isPlaying && round.loop && build.volume > 0.5f; double join = round.from - build.from - build.clip.samples / (double)build.clip.frequency;
                p.trigger[1] = false; sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.Go(6); bool stays = build.isPlaying; build.timeSamples = 31000; p.Go(12); bool gone = !build.isPlaying && !round.isPlaying; Swing(); bool goes = build.isPlaying && build.timeSamples == 31000;
                p.trigger[1] = false;
                Ok(quiet && plays && Math.Abs(join) < 1e-9 && stays && gone && goes, "free roam music waits for your first swing, joins its loop to the sample, fades when you stop and goes on after", $"quiet {quiet}, plays {plays}, stays {stays}, fades {gone}, goes on {goes}");
            }

            // Turning pivots on your head, wherever you stand in the room.
            sw = p.Start(V(0, 0.02f, z), Vector3.zero); p.head = V(0.6f, 1.65f, -0.4f); p.Go(0.5f); Vector3 eye = sw.pos + g.head.o; p.right = new Vector2(1, 0); p.Go(0.3f); Vector3 now = sw.pos + g.head.o; p.right = Vector2.zero; p.Go(0.1f);
            Ok(MathF.Abs(MathF.Abs(g.yaw) - MathF.PI / 6) < 0.01f && G.Dist(eye, now) < 0.05f, "a snap turn is 30 degrees and leaves your eyes where they were", $"{g.yaw * 57.3f:0} degrees, {G.Dist(eye, now) * 100:0} cm");
        }
    }
}
