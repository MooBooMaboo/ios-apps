#include "audio.h"
#include "player.h"

void Audio::play(float freq, float decay, float noise, float gain, float pan, float slide) {
    Voice &o = v[nextVoice++ % 12];
    o = Voice();
    o.t = 0; o.freq = freq; o.decay = decay; o.noise = noise; o.gain = gain; o.pan = pan; o.slide = slide;
}

void Audio::fill(int16_t *out, int n) {
    const float dt = 1 / 48000.f, tau = 6.2831853f;
    uint32_t e = in.events.exchange(0);
    for (int i = 0; i < 2; i++) {
        float pan = i ? .5f : -.5f;
        if (e & (i ? EV_FIRE_R : EV_FIRE_L)) { play(900, 16, .85f, .30f, pan, -5); play(170, 22, 0, .30f, pan, -4); }
        if (e & (i ? EV_LATCH_R : EV_LATCH_L)) { play(1870, 9, .05f, .16f, pan, 0); play(2790, 13, 0, .08f, pan, 0); play(120, 18, .3f, .3f, pan, 0); }
    }
    if (e & EV_RELEASE) play(620, 20, .5f, .14f, 0, 3);
    if (e & EV_MISS) play(210, 25, .1f, .15f, 0, -3);
    if (e & EV_LAND) play(70, 13, .55f, .6f, 0, -3);
    if (e & EV_JUMP) play(150, 15, .6f, .28f, 0, 2);
    if (e & EV_WALL) { play(95, 11, .25f, .45f, 0, 0); play(1240, 16, 0, .07f, 0, 0); }
    if (e & EV_SPLASH) play(90, 3, .95f, .7f, 0, -1);
    if (e & AE_RING) { play(659.3f, 5, 0, .16f, -.2f, 0); play(987.8f, 4, 0, .13f, .2f, 0); }
    if (e & AE_FINISH) { play(523.3f, 2, 0, .16f, 0, 0); play(784, 1.8f, 0, .13f, -.4f, 0); play(1174.7f, 1.6f, 0, .1f, .4f, 0); }
    float speed = in.speed, run = in.run;
    for (int k = 0; k < n; k++) {
        spd += (speed - spd) * .0004f;
        gust += (rng.f() - .5f) * .012f - gust * .0003f;
        // wind: noise through two moving low-passes per ear; louder and brighter with speed
        float s = clampf(spd / 45, 0, 1.4f), cut = clampf(.006f + s * s * .16f * (1 + gust), .004f, .5f), g = .05f + s * s * 1.1f;
        float a = rng.f() * 2 - 1, b = rng.f() * 2 - 1;
        lpL[0] += (a - lpL[0]) * cut; lpL[1] += (lpL[0] - lpL[1]) * cut;
        lpR[0] += (b * .7f + a * .3f - lpR[0]) * cut; lpR[1] += (lpR[0] - lpR[1]) * cut;
        float L = (lpL[0] - lpL[1] * .6f) * g, R = (lpR[0] - lpR[1] * .6f) * g;
        for (int i = 0; i < 2; i++) {
            ten[i] += (in.tension[i] - ten[i]) * .002f;
            rl[i] += (in.reel[i] - rl[i]) * .001f;
            // cable: a string, pitch follows the square root of its load
            float f = 38 + 2.1f * sqrtf(maxf(ten[i], 0));
            humPhase[i] += f * dt; humPhase[i] -= floorf(humPhase[i]);
            float hum = (sinf(tau * humPhase[i]) + .4f * sinf(tau * 2 * humPhase[i])) * clampf(ten[i] / 4500, 0, 1) * .11f;
            reelPhase[i] += (140 + 260 * rl[i]) * dt; reelPhase[i] -= floorf(reelPhase[i]);
            float motor = (reelPhase[i] - .5f) * rl[i] * .07f + sinf(tau * reelPhase[i] * 3) * rl[i] * .02f;
            float x = hum + motor;
            L += x * (i ? .35f : .8f); R += x * (i ? .8f : .35f);
        }
        if (run > .5f) {
            step += run * .36f * dt;
            if (step > 1) { step -= 1; play(85 + 25 * rng.f(), 26, .6f, .24f, rng.f() - .5f, -2); }
        }
        for (Voice &o : v) {
            if (o.t > 4) continue;
            float env = expf(-o.t * o.decay) * minf(1, o.t * 900);
            o.phase += o.freq * maxf(.2f, 1 + o.slide * o.t) * dt; o.phase -= floorf(o.phase);
            o.lp += ((rng.f() * 2 - 1) - o.lp) * .35f;
            float x = (sinf(tau * o.phase) * (1 - o.noise) + o.lp * o.noise * 1.6f) * env * o.gain;
            L += x * (1 - maxf(0, o.pan)); R += x * (1 + minf(0, o.pan));
            o.t += dt;
        }
        auto sat = [](float x) { x = clampf(x * .9f, -1.5f, 1.5f); return x - x * x * x * .1481f; };
        *out++ = (int16_t)(sat(L) * 32000);
        *out++ = (int16_t)(sat(R) * 32000);
    }
}
