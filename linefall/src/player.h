// LINEFALL - courier physics: cables, wall running, ground, flight.
// SI units throughout; everything is a force on a 75 kg body, stepped at 240 Hz.
#pragma once
#include "city.h"

struct Tuning {
    float mass = 75, gravity = 9.81f;
    // cable
    float cableEA = 300e3f;        // N: axial stiffness (tension = EA * strain)
    float cableDamping = .25f;     // of critical, along the cable
    float clutchForce = 4600;      // N: the reel slips above this (about 6 g)
    float reelForce = 2400, reelSpeed = 11;  // winch stall force and no-load speed
    float slackSpeed = 14;         // m/s of loose cable taken in by itself
    float headSpeed = 170, range = 120;
    // air: 0.5 * rho * CdA
    float dragSpread = .42f, dragTuck = .13f, airControl = 3.2f;
    // legs and boots
    float runSpeed = 8.5f, grip = 1.1f, jump = 6.2f;
    float bootForce = 1500;        // N of magnetic pull at full charge
    float wallGrip = 1.0f, wallSpeed = 9.5f, bootSeconds = 5;
    float legPower = 6000;         // W: caps how fast you can climb
};

enum PlayerEvent : uint32_t {
    EV_FIRE_L = 1, EV_FIRE_R = 2, EV_LATCH_L = 4, EV_LATCH_R = 8, EV_RELEASE = 16, EV_LAND = 32,
    EV_JUMP = 64, EV_WALL = 128, EV_SPLASH = 256, EV_MISS = 512
};
enum class Mode { Air, Ground, Wall };

struct Tether {
    enum State { Idle, Flying, Attached } state = Idle;
    static constexpr int kMaxBends = 10;
    V3 target, normal;             // where the head is going
    V3 pt[kMaxBends];              // pt[0] = anchor, the rest = corners the cable lies on
    V3 bendAxis[kMaxBends];        // turn direction at each corner, to know when it unwraps
    int n = 0;
    float fly = 0;                 // metres flown
    float length = 0;              // paid-out cable, whole path
    float tension = 0;
    V3 head;                       // drawing: current head position
    V3 last() const { return pt[n - 1]; }
    float wrapped() const { float s = 0; for (int i = 1; i < n; i++) s += len(pt[i] - pt[i - 1]); return s; }
};

struct PlayerInput {
    V3 move;                       // wanted direction, horizontal, length 0..1
    bool jump = false, dive = false;
    bool fire[2] = {}, reel[2] = {};
    V3 hand[2];                    // hand position relative to the body centre, world axes
    V3 aim[2];                     // unit direction
};

struct Player {
    static constexpr float kStep = 1.f / 240, kRadius = .4f, kSeg = .5f, kFeet = .9f;
    Tuning tune;
    V3 pos, vel;
    Mode mode = Mode::Air;
    Tether cable[2];
    V3 wallN;
    float charge = 1;              // boots, 0..1
    float wallTime = 0, airTime = 0, impact = 0;
    uint32_t events = 0;           // cleared by the caller

    void reset(V3 p);
    void step(const City &c, const PlayerInput &in);         // one 1/240 s step
    bool findAnchor(const City &c, V3 from, V3 dir, Hit &h) const;
    float energy() const { return tune.mass * (.5f * len2(vel) + tune.gravity * pos.y); }

private:
    bool heldJump = false, heldFire[2] = {};
    float noWall = 0, vault = 0, groundGrace = 0;
    void updateCable(const City &c, const PlayerInput &in, int i, V3 &force);
    void wrap(const City &c, Tether &t, V3 hand, V3 prevHand);
    void collide(const City &c);
    bool nearWall(const City &c, float reach, V3 &n) const;
    V3 prevHand[2];
};
