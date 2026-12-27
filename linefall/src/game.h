// LINEFALL - the game: rig, hands, routes, HUD, and the things that move.
#pragma once
#include "audio.h"
#include "hands.h"
#include "player.h"
#include "render.h"

struct Controls {
    float moveX = 0, moveY = 0, turn = 0;        // sticks, -1..1; moveY forward
    bool jump = false, dive = false, fire[2] = {}, reel[2] = {};
    bool nextRoute = false, comfort = false, recentre = false, respawn = false;
    bool faceForward = false;                    // turn the world so you look at the start board
    V3 headPos;                                  // tracking space, metres
    Quat headRot;
    bool tracked[2] = {};                        // else the hand follows the head and its cable
    V3 handPos[2];                               // palm, tracking space
    Quat handRot[2];                             // -z along the straight fingers, +y out of the back of the hand
    Quat aimRot[2];                              // -z is where the cable goes
    float curl[2][5] = {};                       // tracked hands: thumb .. little, 0 straight .. 1 fist
};

struct Route { const char *name; std::vector<V3> rings; float gold; float best = 0; };

class Game {
public:
    City city;
    Player player;
    Audio *audio = nullptr;
    float rumble[2] = {};                        // 0..1, small and large motor of a gamepad
    float haptic[2] = {};                        // 0..1, left and right hand controller
    bool meshHands = false;                      // the platform draws handPose(i) itself; scene() leaves the hands out
    bool touchBoard = false;                     // the start board names VR controllers, not a gamepad

    void init(uint32_t seed);
    void update(float dt, const Controls &c);
    // Tracking space -> world, for this frame's eyes.
    void eyeToWorld(V3 p, Quat q, V3 &wp, Quat &wq) const;
    const std::vector<Quad> &scene();            // dynamic geometry for this frame
    const HandPose &handPose(int i) const { return pose[i]; }
    float vignette() const { return vig; }
    float time() const { return clock; }

    std::vector<Route> routes;
    int route = 0, ring = 0;
    float routeTime = 0;
    bool racing = false;
    float yaw = 0;
    int respawns = 0, finishes = 0;

private:
    Controls ctl, prev;
    V3 origin, prevPos, viewPos, hand[2], spawn, aimDir[2];
    Quat handQ[2];
    HandPose pose[2];
    float acc = 0, clock = 0, vig = 0, message = 0, hudYaw = 0, lastSpeed = 0;
    bool comfort = true, started = false, snapped = false;
    char text[64] = "";
    std::vector<Quad> q;
    V3 headWorld() const;
    Quat rigQ() const { return yawQ(yaw); }
    void poseHands(float dt);
    void poseFingers(float dt);
    void makeRoutes();
    void say(const char *s) { snprintfText(s); message = 4; }
    void snprintfText(const char *s);
    void checkRing();
    void line(V3 a, V3 b, float w, uint32_t rgb);
    void box(V3 c, Quat r, V3 half, uint32_t rgb, Material m = M_FLAT);
    void label(V3 at, Quat r, float px, uint32_t rgb, const char *s, bool centre = true);
    void drawHands(); void drawCables(); void drawRings(); void drawHud(); void drawTraffic(); void drawWind(); void drawBoard();
};
