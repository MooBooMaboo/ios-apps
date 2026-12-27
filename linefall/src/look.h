// LINEFALL - colours and light shared by the CPU and GPU renderers. Linear RGB.
#pragma once
#include "vmath.h"

static const V3 kSun = norm({-.62f, .24f, -.75f});
static const V3 kSunCol = {1.9f, 1.02f, .52f}, kAmb = {.20f, .27f, .40f};
static const V3 kHorizon = {.62f, .36f, .30f}, kHorizonSun = {1.35f, .70f, .30f}, kZenith = {.035f, .075f, .17f};
static const V3 kWalls[6] = {{.42f, .30f, .24f}, {.30f, .33f, .37f}, {.50f, .45f, .38f},
                             {.20f, .25f, .30f}, {.36f, .22f, .19f}, {.24f, .36f, .37f}};
static const V3 kFlats[6] = {{.5f, .5f, .5f}, {.30f, .31f, .33f}, {.38f, .28f, .22f},
                             {.22f, .30f, .31f}, {.55f, .16f, .08f}, {1.0f, .72f, .40f}};
