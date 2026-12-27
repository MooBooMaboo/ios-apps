// LINEFALL - desktop build: one window, gamepad or mouse and keyboard. Same game, same renderer.
// F12 or --stereo shows both eyes side by side.
#include "../game.h"
#include <SDL.h>
#include <stdio.h>
#include <string.h>

static void audioCallback(void *a, Uint8 *out, int bytes) { ((Audio *)a)->fill((int16_t *)out, bytes / 4); }

int main(int argc, char **argv) {
    bool stereo = false;
    int maxFrames = 0;
    for (int i = 1; i < argc; i++) {
        if (!strcmp(argv[i], "--stereo")) stereo = true;
        if (!strcmp(argv[i], "--frames") && i + 1 < argc) maxFrames = atoi(argv[++i]);
    }
    if (SDL_Init(SDL_INIT_VIDEO | SDL_INIT_AUDIO | SDL_INIT_GAMECONTROLLER)) { fprintf(stderr, "SDL: %s\n", SDL_GetError()); return 1; }
    const int EW = 960, EH = 1080;                       // two halves of a 1920x1080 picture
    SDL_Window *win = SDL_CreateWindow("LINEFALL", SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED, 1600, 900, SDL_WINDOW_RESIZABLE);
    SDL_Renderer *ren = win ? SDL_CreateRenderer(win, -1, SDL_RENDERER_PRESENTVSYNC) : nullptr;
    if (!ren && win) ren = SDL_CreateRenderer(win, -1, SDL_RENDERER_SOFTWARE);
    SDL_Texture *tex = ren ? SDL_CreateTexture(ren, SDL_PIXELFORMAT_ABGR8888, SDL_TEXTUREACCESS_STREAMING, 2 * EW, EH) : nullptr;
    if (!tex) { fprintf(stderr, "SDL: %s\n", SDL_GetError()); return 1; }
    SDL_RenderSetLogicalSize(ren, 2 * EW, EH);
    static Game g; static Audio au; static Renderer r;
    g.audio = &au;
    g.init(7);
    r.init(EW, EH, SDL_GetCPUCount() - 1);
    SDL_AudioSpec want{}, got;
    want.freq = 48000; want.format = AUDIO_S16SYS; want.channels = 2; want.samples = 512; want.callback = audioCallback; want.userdata = &au;
    SDL_AudioDeviceID dev = SDL_OpenAudioDevice(nullptr, 0, &want, &got, 0);
    if (dev) SDL_PauseAudioDevice(dev, 0);
    SDL_GameController *pad = nullptr;
    std::vector<uint32_t> px(2 * EW * EH);
    float yaw = 0, pitch = 0;
    bool quit = false;
    Uint64 last = SDL_GetPerformanceCounter();
    SDL_SetRelativeMouseMode(SDL_TRUE);
    for (int frame = 0; !quit && (!maxFrames || frame < maxFrames); frame++) {
        SDL_Event e;
        while (SDL_PollEvent(&e)) {
            if (e.type == SDL_QUIT || (e.type == SDL_KEYDOWN && e.key.keysym.sym == SDLK_ESCAPE)) quit = true;
            if (e.type == SDL_KEYDOWN && e.key.keysym.sym == SDLK_F12 && !e.key.repeat) stereo = !stereo;
            if (e.type == SDL_MOUSEMOTION) { yaw -= e.motion.xrel * .0022f; pitch = clampf(pitch - e.motion.yrel * .0022f, -1.5f, 1.5f); }
            if (e.type == SDL_CONTROLLERDEVICEADDED && !pad) pad = SDL_GameControllerOpen(e.cdevice.which);
            if (e.type == SDL_CONTROLLERDEVICEREMOVED && pad) { SDL_GameControllerClose(pad); pad = nullptr; }
        }
        Uint64 now = SDL_GetPerformanceCounter();
        float dt = (float)(now - last) / SDL_GetPerformanceFrequency();
        last = now;
        const Uint8 *k = SDL_GetKeyboardState(nullptr);
        Uint32 m = SDL_GetMouseState(nullptr, nullptr);
        Controls c;
        c.moveX = (float)(k[SDL_SCANCODE_D] - k[SDL_SCANCODE_A]);
        c.moveY = (float)(k[SDL_SCANCODE_W] - k[SDL_SCANCODE_S]);
        c.jump = k[SDL_SCANCODE_SPACE]; c.dive = k[SDL_SCANCODE_LCTRL];
        c.fire[0] = m & SDL_BUTTON_LMASK; c.fire[1] = m & SDL_BUTTON_RMASK;
        c.reel[0] = c.reel[1] = k[SDL_SCANCODE_LSHIFT];
        c.nextRoute = k[SDL_SCANCODE_TAB]; c.comfort = k[SDL_SCANCODE_C]; c.respawn = k[SDL_SCANCODE_R];
        if (pad) {
            auto ax = [&](SDL_GameControllerAxis a) { float x = SDL_GameControllerGetAxis(pad, a) / 32767.f; return fabsf(x) < .15f ? 0.f : x; };
            auto bt = [&](SDL_GameControllerButton b) { return SDL_GameControllerGetButton(pad, b) != 0; };
            c.moveX = clampf(c.moveX + ax(SDL_CONTROLLER_AXIS_LEFTX), -1, 1);
            c.moveY = clampf(c.moveY - ax(SDL_CONTROLLER_AXIS_LEFTY), -1, 1);
            yaw -= ax(SDL_CONTROLLER_AXIS_RIGHTX) * 2.6f * dt;     // on a flat screen the stick looks around
            pitch = clampf(pitch - ax(SDL_CONTROLLER_AXIS_RIGHTY) * 2 * dt, -1.5f, 1.5f);
            c.fire[0] |= ax(SDL_CONTROLLER_AXIS_TRIGGERLEFT) > .25f; c.fire[1] |= ax(SDL_CONTROLLER_AXIS_TRIGGERRIGHT) > .25f;
            c.reel[0] |= bt(SDL_CONTROLLER_BUTTON_LEFTSHOULDER); c.reel[1] |= bt(SDL_CONTROLLER_BUTTON_RIGHTSHOULDER);
            c.jump |= bt(SDL_CONTROLLER_BUTTON_A); c.dive |= bt(SDL_CONTROLLER_BUTTON_B);
            c.comfort |= bt(SDL_CONTROLLER_BUTTON_X); c.nextRoute |= bt(SDL_CONTROLLER_BUTTON_Y); c.respawn |= bt(SDL_CONTROLLER_BUTTON_START);
            SDL_GameControllerRumble(pad, (Uint16)(g.rumble[1] * 50000), (Uint16)(g.rumble[0] * 40000), 60);
        }
        c.headRot = yawPitch(yaw, pitch);
        g.update(dt, c);
        EyeView v[2];
        for (int i = 0; i < 2; i++) {
            V3 wp; Quat wq;
            g.eyeToWorld(rotate(c.headRot, {stereo ? (i ? .032f : -.032f) : 0, 0, 0}), c.headRot, wp, wq);
            // flat: one 106 degree wide picture in two halves; stereo: a whole view each
            v[i] = {wp, wq, stereo ? .9f : i ? 0 : 1.33f, stereo ? .9f : i ? 1.33f : 0, stereo ? 1.01f : .748f, stereo ? 1.01f : .748f,
                    px.data() + i * EW, 2 * EW};
        }
        r.render(g.city, g.scene(), v, g.vignette(), g.time());
        SDL_UpdateTexture(tex, nullptr, px.data(), 2 * EW * 4);
        SDL_RenderClear(ren);
        SDL_RenderCopy(ren, tex, nullptr, nullptr);
        SDL_RenderPresent(ren);
    }
    if (dev) SDL_CloseAudioDevice(dev);
    r.shutdown();
    SDL_Quit();
    return 0;
}
