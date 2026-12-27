// LINEFALL - every sound is synthesised here; there are no audio files.
#pragma once
#include "vmath.h"
#include <atomic>

struct AudioParams {                  // written by the game thread, read by the audio thread
    std::atomic<float> speed{0}, tension[2]{}, reel[2]{}, run{0};
    std::atomic<uint32_t> events{0};  // PlayerEvent bits | AE_*
};
enum AudioEvent : uint32_t { AE_RING = 1u << 16, AE_FINISH = 1u << 17 };

class Audio {
public:
    AudioParams in;
    void fill(int16_t *stereo, int frames); // 48 kHz
private:
    struct Voice { float t = 9, freq = 0, decay = 1, noise = 0, gain = 0, pan = 0, slide = 0, phase = 0, lp = 0; } v[12];
    int nextVoice = 0;
    float lpL[2] = {}, lpR[2] = {}, reelPhase[2] = {}, humPhase[2] = {}, spd = 0, ten[2] = {}, rl[2] = {}, step = 0, gust = 0;
    Rng rng{99};
    void play(float freq, float decay, float noise, float gain, float pan, float slide);
};
