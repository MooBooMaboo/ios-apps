using UnityEngine;

namespace Duskline
{
    /// Focus. It fills as you go, faster when you fight well, and buys slow motion or one finisher.
    public class Tempo
    {
        public const float FULL = 100f, SLOW = 0.3f, LEAST = 12f;
        public float left = FULL, rate = 1f, free; public bool on; bool _key;          // free: real seconds of it that cost you nothing
        public bool Full => left >= FULL;
        public void Gain(float x) { if (!on) left = Mathf.Min(FULL, left + x); }
        public void Off() { on = false; rate = 1f; free = 0f; }

        /// Real seconds in. Out comes how fast the world runs; you yourself never slow down.
        public float Step(float dt, bool key, bool fighting)
        {
            if (key && !_key) on = !on && left >= LEAST;
            _key = key;
            if (on) { left -= 16f * dt; if (left <= 0f) { left = 0f; on = false; } } else Gain((fighting ? 2.5f : 14f) * dt);
            free -= dt; return rate = Mathf.MoveTowards(rate, on || free > 0f ? SLOW : 1f, 5f * dt);
        }
    }
}
