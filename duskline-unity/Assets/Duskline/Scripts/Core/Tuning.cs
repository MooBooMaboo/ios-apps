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

        // Web zip: a really hard yank and the line hauls you in, up to the tension limit above
        public const float ZIP_FROM = 4.2f;          // m/s of arm speed away from the anchor. Lower = easier to set off
        public const float ZIP_STROKE = 0.15f;       // metres the arm must pull that fast, so a tracking glitch never does it
        public const float ZIP_TIME = 0.35f;         // seconds of pull
        public const float ZIP_SPEED = 32f;          // fastest it brings you towards the anchor
        public const float ZIP_EASE = 1f;            // and never more than this many times the distance left, so it lets go before the wall
        public const float ZIP_HOP = 4f;             // off your feet first, instead of scraping along the street

        // Wrapping, and webs left behind
        public const int MAX_BENDS = 40;             // corners one line may lie round: ten times round a tower
        public const int WEBS = 12;                  // left behind at once; the oldest goes first
        public const float WEB_TIE = 1.6f;           // how far from your hand a wall or floor may be to tie the web to
        public const float WEB_REACH = 0.5f;         // a web is thin, so easier to catch than a ledge
        public const float WEB_HANG = 0.15f;         // steeper than this and one hand slides down it; two hands always hold
        public const float WEB_DRAG = 0.012f;
        public const float WEB_BRAKE = 30f;          // how hard it slows you before the end

        // Throw: your arm going forward as you let go
        public const float THROW_GAIN = 0.2f;        // most it adds, as a share of your speed
        public const float THROW_FROM = 1.2f, THROW_FULL = 4.5f;      // m/s of arm along your path
        public const float THROW_TIME = 0.15f;       // spread over this long, so it is a push and not a jolt

        // Slingshot: feet on the ground, both lines out, step back, let go of both
        public const float SLING_FULL = 3.2f;        // metres back for the whole launch
        public const float SLING_SPEED = 38f;
        public const float SLING_TIME = 0.42f;
        public const float SLING_GRACE = 0.2f;       // seconds the second hand may be late
        public const float SLING_LIFT = 0.45f;       // at least this steep

        // Arms in the air
        public const float DIVE_PULL = 10f;          // extra fall with your arms at your sides
        public const float GLIDE_SINK = 10f;         // fall speed with your arms out wide
        public const float GLIDE_LIFT = 27f;         // how hard it brakes towards that
        public const float GLIDE_PUSH = 6f, GLIDE_SPEED = 20f, GLIDE_TURN = 0.9f;

        // Wall run
        public const float WALL_RUN_FROM = 6f;       // along the wall, to get onto it with your arms alone
        public const float WALL_RUN_SPEED = 11f;
        public const float WALL_RUN_LIFT = 9f;       // how fast you go up it with the stick held into the wall
        public const float WALL_RUN_GAP = 0.45f;
        public const float WALL_JUMP_OUT = 7.5f, WALL_JUMP_UP = 7f;
        // Straight up a wall: it is your floor until you run off the top
        public const float CLIMB_SPEED = 12f, CLIMB_MAX = 30f, CLIMB_FROM = 7f;
        public const float CLIMB_OUT = 14f;          // slowest you fly off the top
        public const float HAUL_GAIN = 13f;          // speed for every metre your arm pulls on a web up there
        public const float PERCH_PULL = 6.5f, PERCH_WALK = 2.6f, PERCH_CATCH = 0.7f;      // how briskly you swing up onto a web, walk along it, and how near one your feet find it

        // To somebody, on two webs
        public const float DASH_SPEED = 20f, DASH_EASE = 7f, DASH_PULL = 150f;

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
        public const float STEP = 0.30f;             // kerbs and steps up to here you just walk up and down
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
