using UnityEngine;

namespace Duskline
{
    /// Where the game opens: the highest roof uptown at the foot of its own neon sign. The menu hangs in the sign, the city lies next to it.
    public partial class City
    {
        public Start lobby, board;                                                          // where you stand; the middle of the menu, facing you

        void Lobby()
        {
            Vector3 at = V(44f, 116.2f, 280.5f); at.y = world.FloorBelow(at + G.Up * 3f);
            lobby = new Start { pos = at, yaw = -0.20f };                                    // the towers and the sunset on your left, the sign on your right
            const float turn = -0.55f; var b = new Basis(G.Up, turn); Vector3 foot = at + b * V(0, 0, -5.6f), face = b * V(0, 0, 1);
            board = new Start { pos = foot + G.Up * 1.95f + face * 0.22f, yaw = turn };
            Fix(Fit.SignFrame, foot, turn, V(0.38f, 1f, 1f)); Feel(foot, turn, V(-2.2f, 0f, -0.12f), V(2.2f, 5f, 0.12f));
            letterings.Add(new Lettering { text = "DUSKLINE", at = foot + G.Up * 4.25f + face * 0.2f, yaw = turn, height = 1.05f, wide = 4.6f, glow = 2.6f, color = V(1f, 0.13f, 0.12f) });
            Fix(Fit.Bench, at + V(-3.4f, 0, -2.6f), 0.35f); Fix(Fit.Planter, at + V(-5.2f, 0, -3.6f)); Fix(Fit.Planter, at + V(6.2f, 0, -3.0f)); Fix(Fit.Parasol, at + V(-4.6f, 0, -0.8f));
        }
    }
}
