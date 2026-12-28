namespace Duskline
{
    /// Every number that decides how the swing feels lives here.
    /// Metres, seconds. Accelerations are per unit mass, so "tension 80" means 80 m/s^2.
    public static class T
    {
        public const float SUBSTEP = 1f / 240f;

        // World
        public const float GRAVITY = 13f;            // above 9.8 on purpose: at skyscraper scale real gravity reads as floaty
        public const float DRAG = 0.0009f;           // quadratic air drag
        public const float FALL_SOFT_CAP = 58f;      // extra drag beyond this speed, so long drops stay readable
        public const float FALL_CAP_DRAG = 0.02f;

        // Line
        public const float LINE_RANGE = 140f;
        public const float SHOT_SPEED = 340f;        // line tip speed
        public const float ROPE_HZ = 5f;             // stiffness of the line as a spring frequency
        public const float ROPE_DAMPING = 1f;        // 1 = critically damped: catches, never bounces
        public const float MAX_TENSION = 80f;        // clutch: above this the winch slips instead of jerking your view
        public const float CATCH_KEEP = 0.68f;       // share of speed lost in a catch that is turned into swing instead
        public const float REDIRECT_MAX = 40f;       // and how hard that steering may push
        public const float SLACK_TAKE_UP = 6f;       // m/s of loose line the winch pulls in by itself
        public const float MIN_LENGTH = 2.2f;
        public const float PAD = 0.05f;              // gap between the line and the walls it touches

        // Winch (grip)
        public const float REEL_SPEED = 15f;
        public const float REEL_RAMP = 0.3f;         // seconds to reach full reel speed
        public const float REEL_TENSION_LIMIT = 55f;

        // Arm yank: pulling your hand in moves you one-to-one; past the threshold the winch multiplies it
        public const float YANK_THRESHOLD = 1.1f;
        public const float YANK_GAIN = 2.4f;

        // Ground guard: shortens the line on the way down so the arc clears the street
        public const float GUARD_CLEARANCE = 3.2f;
        public const float GUARD_RATE = 16f;

        // Keel: anchors sit on walls, so a pure pendulum would drag you across the street into them.
        // This holds you in the vertical plane you are travelling in. The force is sideways to your
        // motion, so it does no work. Look towards the anchor and it lets go, so corners still whip.
        public const float KEEL = 0.9f;

        // Air control
        public const float STEER = 9f;               // sideways acceleration from the stick (turns you, adds no speed)
        public const float AIR_PUSH = 4.5f;          // forward push from the stick
        public const float AIR_PUSH_MAX_SPEED = 34f;
        public const float RELEASE_BOOST = 3.2f;     // added along your path for letting go on the upswing
        public const float BOOST_MAX_SPEED = 48f;

        // Wall slip: bends a glancing path along the wall. Turns velocity, never adds or removes speed.
        public const float SLIP_LOOK = 0.75f;
        public const float SLIP_ACCEL = 26f;
        public const float SLIP_MARGIN = 2.2f;

        // Feet and hands
        public const float RUN_SPEED = 8f;
        public const float RUN_ACCEL = 45f;
        public const float SLIDE_DECEL = 7f;
        public const float JUMP = 7.5f;
        public const float CLIMB_REACH = 0.30f;      // how far from your fist something may be and still be grabbed
        public const float VAULT_GAIN = 1.5f;        // letting go of a hold throws you this much harder than you pulled
        public const float BODY_RADIUS = 0.32f;
        public const float SKID_FROM = 9f;           // catch a wall faster than this and your hands drag along it first
        public const float SKID_DECEL = 34f;
        public const float ARMS_GIVE = 13f;          // how quickly your arms soak up a hard catch

        // Hands on surfaces
        public const float FIST = 0.045f;            // radius of a closed hand
        public const float TIP = 0.016f;             // and of the fingertips
        public const float SHOVE_FROM = 1.3f;        // slap a wall faster than this and it throws you back
        public const float SHOVE_GAIN = 1.7f;
        public const float SHOVE_MAX = 8.5f;

        // Vault: up and over anything between knee and chest
        public const float VAULT_LOW = 0.34f;
        public const float VAULT_HIGH = 1.55f;
        public const float VAULT_AIR = 1.25f;        // clipping a roof edge this far below its top still carries you over
        public const float VAULT_OUT = 4.2f;         // slowest you come off the far side
    }
}
