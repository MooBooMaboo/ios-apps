using UnityEngine;

namespace Duskline
{
    /// The island does not wait for you: now and then somebody is up to something on a roof or in the park nearby. A red mark on your map, and what you do about it is up to you.
    public partial class Game
    {
        public Bout crime; public bool crimes = true; float _crimeT = 20f, _crimeAge; int _stopped, _crimeN; Vector3 _bodies; bool _left;
        const float NEAR = 75f, GONE = 135f, FAR = 330f;

        /// Every frame out in the city, when nothing else is on.
        void Trouble(float dt)
        {
            if (_left && fight.Left == 0 && G.Dist(player.pos, _bodies) > 45f) { fight.Clear(); _left = false; }          // nobody vanishes while you look
            if (!crimes || auto || lesson != null || run != null || _lobby || bout != null && !bout.street) { if (crime != null) { crime = null; _crimeT = 20f; } return; }
            if (crime == null)
            {
                _crimeT -= dt; if (_crimeT > 0f) return;
                crime = Bout.Near(city, fight, player.pos, _crimeN * 7 + _frame, Mathf.Min(_stopped, 9)); _crimeT = 0.4f; _crimeAge = 0f; if (crime == null) return;          // nothing close by: look again in a moment
                _crimeN++; Say(crime.plan.name + ", " + Mathf.RoundToInt(G.Dist(crime.mid, player.pos) / 10f) * 10 + " m: the red mark on your map", 5f); sound.Play("warn", 0.6f, 0f, 0.8f); Buzz(0.4f, 120); return;
            }
            float far = G.Dist(crime.mid, player.pos); _crimeAge += dt;
            if (bout == null) { if (far < NEAR) { _left = false; bout = crime; bout.Begin(); } else if (far > FAR || _crimeAge > 240f) Over(6f); }
            else if (far > GONE) { Say("They got away"); Over(15f); fight.Clear(); }
        }
        void Over(float wait) { crime = null; _crimeT = wait; if (bout != null && bout.street) bout = null; }

        void Justice(BoutEvent e)
        {
            if (e == BoutEvent.Wave) { Say("More of them!", 2f); sound.Play("gate2", 0.6f); }
            else if (e == BoutEvent.Won)
            {
                _stopped++; if (keep) { PlayerPrefs.SetInt("crimes", _stopped); PlayerPrefs.Save(); }
                Say("Crime stopped  ×" + _stopped, 4f); sound.Play("finish", 0.8f); Buzz(0.7f, 200); fight.tempo.left = Tempo.FULL; fight.webs = Fight.WEBS; _bodies = bout.mid; _left = true; Over(28f);
            }
            else if (e == BoutEvent.Lost)
            {
                City.Start s = bout.start; Say("They got you, and got away", 3f); Buzz(1f, 400); sound.Play("down", 1f); Over(20f); Dark(() => { fight.Clear(); Stand(s); });
            }
        }
    }
}
