class_name T
## Every number that decides how the swing feels lives here.
## Units: metres, seconds. Accelerations are per unit mass, so "tension 80" means 80 m/s^2.

const SUBSTEP := 1.0 / 240.0

# World
const GRAVITY := 13.0            ## above 9.8 on purpose: at skyscraper scale real gravity reads as floaty
const DRAG := 0.0009             ## quadratic air drag
const FALL_SOFT_CAP := 58.0      ## extra drag beyond this speed, so long drops stay readable
const FALL_CAP_DRAG := 0.02

# Line
const LINE_RANGE := 140.0
const SHOT_SPEED := 340.0        ## line tip speed
const ROPE_HZ := 5.0             ## stiffness of the line as a spring frequency
const ROPE_DAMPING := 1.0        ## 1 = critically damped: catches, never bounces
const MAX_TENSION := 80.0        ## clutch: above this the winch slips instead of jerking your view
const CATCH_KEEP := 0.68         ## share of speed lost in a catch that is turned into swing instead
const REDIRECT_MAX := 40.0       ## and how hard that steering may push
const SLACK_TAKE_UP := 6.0       ## m/s of loose line the winch pulls in by itself
const MIN_LENGTH := 2.2
const PAD := 0.05                ## gap between the line and the walls it touches

# Winch (grip)
const REEL_SPEED := 15.0
const REEL_RAMP := 0.3           ## seconds to reach full reel speed
const REEL_TENSION_LIMIT := 55.0

# Arm yank: pulling your hand in moves you one-to-one; past the threshold the winch multiplies it
const YANK_THRESHOLD := 1.1
const YANK_GAIN := 2.4

# Ground guard: shortens the line on the way down so the arc clears the street
const GUARD_CLEARANCE := 3.2
const GUARD_RATE := 16.0

## Keel: anchors sit on walls, so a pure pendulum would drag you across the street into them.
## This holds you in the vertical plane you are travelling in. The force is sideways to your
## motion, so it does no work. Look towards the anchor and it lets go, so corners still whip.
const KEEL := 0.9

# Air control
const STEER := 9.0               ## sideways acceleration from the stick (turns you, adds no speed)
const AIR_PUSH := 4.5            ## forward push from the stick
const AIR_PUSH_MAX_SPEED := 34.0
const RELEASE_BOOST := 3.2       ## added along your path for letting go on the upswing
const BOOST_MAX_SPEED := 48.0

# Wall slip: bends a glancing path along the wall. Turns velocity, never adds or removes speed.
const SLIP_LOOK := 0.75
const SLIP_ACCEL := 26.0
const SLIP_MARGIN := 2.2

# Feet and hands
const RUN_SPEED := 8.0
const RUN_ACCEL := 45.0
const SLIDE_DECEL := 7.0
const JUMP := 7.5
const CLIMB_REACH := 0.30        ## how far from your fist something may be and still be grabbed
const VAULT_GAIN := 1.5          ## letting go of a hold throws you this much harder than you pulled
const BODY_RADIUS := 0.32
const SKID_FROM := 9.0           ## catch a wall faster than this and your hands drag along it first
const SKID_DECEL := 34.0
const ARMS_GIVE := 13.0          ## how quickly your arms soak up a hard catch

# Hands on surfaces
const FIST := 0.045              ## radius of a closed hand
const TIP := 0.016               ## and of the fingertips
const SHOVE_FROM := 1.3          ## slap a wall faster than this and it throws you back
const SHOVE_GAIN := 1.7
const SHOVE_MAX := 8.5

# Vault: up and over anything between knee and chest
const VAULT_LOW := 0.34
const VAULT_HIGH := 1.55
const VAULT_AIR := 1.25          ## clipping a roof edge this far below its top still carries you over
const VAULT_OUT := 4.2           ## slowest you come off the far side
