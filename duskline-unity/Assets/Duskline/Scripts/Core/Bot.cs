using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Autopilot. Plays through the same inputs a person has: two hands, trigger, grip, stick.
    /// Before each shot it imagines a few swings with the real physics and takes the best one.
    /// Sets the medal times, proves every route is flyable and flies the demo.
    public class Bot
    {
        static readonly float[] Releases = { 0.3f, 0.5f, 0.75f }, Yaws = { 0f, 0.2f, 0.4f, 0.65f }, Pitches = { 0.45f, 0.65f, 0.85f, 1.05f };
        struct Plan { public bool ok, reel; public Pick target; public float release; }

        readonly Swinger sim;
        readonly Controls simIn = new Controls();
        int side;
        float hold, rest, off;
        Plan plan;
        Vector3 fwd = G.Forward;

        public Bot(SolidWorld w)
        {
            sim = new Swinger(w) { movers = null, substep = 1f / 60f };       // daydreams do not drive the traffic
        }

        static Vector3 Heading(Vector3 p, Vector3 goal, bool more, Vector3 after)
        {
            var to = new Vector3(goal.x - p.x, 0, goal.z - p.z);
            float dist = G.Len(to);
            Vector3 o = G.Norm(to);
            if (more && dist < 24f) o = G.Norm(G.Lerp(o, G.Norm(new Vector3(after.x - p.x, 0, after.z - p.z)), (1f - dist / 24f) * 0.5f));
            return o;
        }

        static void Steer(Swinger sw, Controls c, Vector3 dir)
        {
            c.move = dir; c.look = dir;
            float speed = G.Flat(sw.vel);
            if (speed <= 6f) return;
            float lat = (-sw.vel.x * dir.z + sw.vel.z * dir.x) / speed;
            c.move = G.Limit(c.move + new Vector3(dir.z, 0, -dir.x) * (lat * 2f), 1f);
        }

        static float SwingAngle(Swinger sw, int i, Controls c, Vector3 dir)
        {
            Vector3 d = sw.pos + c.hands[i].pos - sw.lines[i].Pivot;
            return Mathf.Atan2(d.x * dir.x + d.z * dir.z, Mathf.Max(0.1f, -d.y));
        }

        public void Drive(float dt, Swinger sw, Controls c, Vector3 goal, bool more, Vector3 after)
        {
            // Down in the street right under the gate? No swing goes straight up: fly on a block and come back with height.
            off -= dt;
            if (off <= 0f && goal.y - sw.pos.y > 20f && G.Flat(goal - sw.pos) < 25f && G.Len(sw.vel) < 18f) off = 9f;
            if (off > 0f)
            {
                Vector3 on = more ? after - goal : fwd; on.y = 0f;
                if (G.Flat(goal - sw.pos) > 60f) off = 0f; else { goal += G.Norm(on) * 80f; more = false; }
            }
            fwd = Heading(sw.pos, goal, more, after);
            Steer(sw, c, fwd);
            c.jump = sw.grounded;
            rest -= dt;
            int i = side;
            SwingLine line = sw.lines[i]; HandInput hand = c.hands[i];
            if (line.state == LineState.Idle)
            {
                hand.fire = hand.reel = false;
                if (rest <= 0f && !sw.grounded && sw.vel.y < 6f) Shoot(sw, c, i, goal, more, after);
                return;
            }
            hold += dt;
            if (line.state != LineState.Attached) return;
            float ang = SwingAngle(sw, i, c, fwd);
            hand.reel = plan.reel && ang < 0.15f;
            if (ang > plan.release || hold > 4f || (ang > 0.2f && sw.vel.y < 0f))
            {
                hand.fire = hand.reel = false;
                side = 1 - i; hold = 0f; rest = 0.1f;
            }
        }

        readonly List<KeyValuePair<float, Pick>> _found = new List<KeyValuePair<float, Pick>>();

        void Shoot(Swinger sw, Controls c, int i, Vector3 goal, bool more, Vector3 after)
        {
            float speed = G.Flat(sw.vel);
            Vector3 h = sw.pos + c.hands[i].pos;
            _found.Clear();
            for (int k = 0; k < 2; k++)
            {
                float s = (k == 0) == (i == 1) ? 1f : -1f;
                foreach (float yaw in Yaws)
                    foreach (float pitch in Pitches)
                    {
                        float co = Mathf.Cos(pitch), sn = Mathf.Sin(yaw * s), cs = Mathf.Cos(yaw * s);
                        Pick p = SwingLine.Find(sw.world, h, new Vector3((fwd.x * cs - fwd.z * sn) * co, Mathf.Sin(pitch), (fwd.x * sn + fwd.z * cs) * co), false);
                        if (!p.ok) continue;
                        Vector3 d = p.point - h; float len = G.Len(d);
                        if (d.y < 8f || len > 90f) continue;
                        _found.Add(new KeyValuePair<float, Pick>(-Mathf.Abs(G.Dot(d, fwd) - 10f - speed * 0.5f) - Mathf.Abs(len - 32f) * 0.4f, p));
                    }
            }
            _found.Sort((a, b) => b.Key.CompareTo(a.Key));
            float best = Imagine(sw, c, i, Pick.None, 0f, false, goal, more, after);
            var chosen = new Plan();
            for (int f = 0; f < Mathf.Min(7, _found.Count); f++)
                foreach (float release in Releases)
                    for (int reel = speed < 26f ? 1 : 0; reel >= 0; reel--)
                    {
                        float score = Imagine(sw, c, i, _found[f].Value, release, reel == 1, goal, more, after);
                        if (score > best + 1f) { best = score; chosen = new Plan { ok = true, target = _found[f].Value, release = release, reel = reel == 1 }; }
                    }
            rest = 0.12f;
            if (!chosen.ok) { if (_found.Count == 0) side = 1 - i; return; }
            plan = chosen;
            c.hands[i].target = chosen.target;
            c.hands[i].fire = true;
            hold = 0f;
        }

        /// Fly one candidate forward at a coarse step and score how it treats the next gate.
        float Imagine(Swinger sw, Controls c, int i, Pick target, float release, bool reel, Vector3 goal, bool more, Vector3 after)
        {
            const float dt = 1f / 60f;
            Controls q = simIn;
            sim.Teleport(sw.pos); sim.vel = sw.vel;
            for (int k = 0; k < 2; k++) { q.hands[k].pos = c.hands[k].pos; q.hands[k].tip = c.hands[k].tip; q.hands[k].fire = q.hands[k].reel = false; }
            q.head = c.head; q.jump = false;
            bool held = target.ok, hit = false;
            if (held) { q.hands[i].target = target; q.hands[i].fire = true; }
            float near = 1e9f, score = 0f, tail = held ? 0.9f : 1.4f, prev = 1e9f, t = 0f;
            while (t < 4.5f && tail > 0f)
            {
                Vector3 dir = Heading(sim.pos, goal, more, after);
                float dist = G.Flat(goal - sim.pos);
                Steer(sim, q, dir);
                if (held && sim.lines[i].state == LineState.Attached)
                {
                    float ang = SwingAngle(sim, i, q, dir);
                    q.hands[i].reel = reel && ang < 0.15f;
                    if (ang > release || (ang > 0.2f && sim.vel.y < 0f)) { held = false; q.hands[i].fire = q.hands[i].reel = false; }
                }
                sim.Step(dt, q);
                foreach (Deed e in sim.events) if (e.type == Did.Bump || e.type == Did.Land) score -= 12f + e.speed * 2f;
                sim.events.Clear();
                foreach (SwingLine l in sim.lines) l.events.Clear();
                float d3 = G.Dist(sim.pos + new Vector3(0, 1.2f, 0), goal);
                near = Mathf.Min(near, d3);
                if (!hit && near < 7f && d3 > near)
                {
                    hit = true;
                    score += 90f - t * 8f - near * 2f;
                    if (more) { goal = after; more = false; }
                }
                else if (!hit && dist > prev + 0.05f && d3 > 7f && prev < 20f) score -= 1.6f;      // sailing past it
                prev = dist;
                if (sim.pos.y < goal.y - 24f) score -= 0.8f;
                if (!held) tail -= dt;
                t += dt;
            }
            float along = G.Dot(sim.vel, Heading(sim.pos, goal, false, after)), high = sim.pos.y - goal.y;
            return score - G.Flat(sim.pos - goal) * 0.9f + Mathf.Min(along, 34f) * 1.1f - Mathf.Max(0f, high - 14f) * 1.5f - Mathf.Max(0f, -high - 8f) * 1.5f;
        }
    }
}
