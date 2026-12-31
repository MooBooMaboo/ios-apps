using System.Collections.Generic;

namespace Duskline
{
    /// What to press, by what it does. Prompts say [web] and Sheet.Keyed draws the button you have for it.
    public static class Keys
    {
        public static bool Headset = true;
        static readonly Dictionary<string, (string vr, string desk)> All = new Dictionary<string, (string, string)>
        {
            ["web"] = ("TRIGGER", "MOUSE"), ["reel"] = ("GRIP", "SHIFT"), ["zip"] = ("YANK ARM", "Q"), ["pull"] = ("YANK ARM", "Q"), ["jump"] = ("A", "SPACE"), ["up"] = ("A OR X", "SPACE"), ["clap"] = ("CLAP", "B"), ["both"] = ("YANK BOTH ARMS", "Q"), ["flip"] = ("B", "SPACE"), ["flow"] = ("CLICK RIGHT STICK", "T"), ["spin"] = ("RIGHT STICK", "ARROWS"),
            ["leave"] = ("HOLD A", "F"), ["slow"] = ("B", "R"), ["grab"] = ("GRIP", "X"), ["punch"] = ("FIST", "E"), ["upper"] = ("FIST UP", "SHIFT + E"), ["hook"] = ("FIST ROUND THE SIDE", "A + E"), ["over"] = ("FIST DOWN", "S + E"), ["menu"] = ("Y", "M"),
            ["lean"] = ("MOVE HEAD", "A / D"), ["duck"] = ("DUCK", "CTRL"), ["move"] = ("LEFT STICK", "WASD"), ["dive"] = ("ARMS IN", "C"), ["glide"] = ("ARMS OUT", "G"), ["crouch"] = ("CROUCH", "CTRL"), ["view"] = ("", "V"), ["turn"] = ("RIGHT STICK", "MOUSE"), ["run"] = ("PUMP ARMS", "W"),
            ["sweep"] = ("OPEN HAND", "Z"), ["take"] = ("BOTH HANDS DOWN", "F"), ["clash"] = ("FISTS TOGETHER", "B"), ["past"] = ("LEFT STICK", "W"), ["tools"] = ("CHEST, ARM, HIPS", "1 TO 4"),
        };
        public static string Name(string what) => !All.TryGetValue(what, out var k) ? what : Headset ? k.vr : k.desk;
        public static bool Knows(string what) => All.ContainsKey(what);
    }
}
