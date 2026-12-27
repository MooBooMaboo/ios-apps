// LINEFALL - Meta Quest: a native OpenXR app. Eyes, both controllers, haptics, sound.
// The same file builds on Linux against any OpenXR runtime with XR_MNDX_egl_enable, to test without a headset.
#include "../game.h"
#include "../gl/glrender.h"
#ifdef __ANDROID__
#include <aaudio/AAudio.h>
#include <android/log.h>
#include <android_native_app_glue.h>
#include <jni.h>
#include <sys/prctl.h>
#define XR_USE_PLATFORM_ANDROID
#define logf(...) __android_log_print(ANDROID_LOG_INFO, "LINEFALL", __VA_ARGS__)
#else
#define XR_USE_PLATFORM_EGL
#define logf(...) (printf(__VA_ARGS__), putchar('\n'), fflush(stdout))
#endif
#define XR_USE_GRAPHICS_API_OPENGL_ES
#include <EGL/egl.h>
#include <EGL/eglext.h>
#include <GLES3/gl3.h>
#include <openxr/openxr.h>
#include <openxr/openxr_platform.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#ifndef GL_TIME_ELAPSED_EXT
#define GL_TIME_ELAPSED_EXT 0x88BF
#endif
#ifndef GL_GPU_DISJOINT_EXT
#define GL_GPU_DISJOINT_EXT 0x8FBB
#endif

static Game g_game;
static Audio g_audio;
static GlRenderer g_render;

// ---- EGL ------------------------------------------------------------------------------------
static EGLDisplay s_display;
static EGLConfig s_config;
static EGLContext s_context;

static bool openGl() {
#ifdef __ANDROID__
    s_display = eglGetDisplay(EGL_DEFAULT_DISPLAY);
#else
    s_display = eglGetPlatformDisplay(EGL_PLATFORM_SURFACELESS_MESA, EGL_DEFAULT_DISPLAY, nullptr);
#endif
    if (!eglInitialize(s_display, nullptr, nullptr)) return false;
    eglBindAPI(EGL_OPENGL_ES_API);
    // Picked by hand: eglChooseConfig on Android may hand back multisampled configurations.
    EGLConfig all[1024];
    EGLint n = 0;
    eglGetConfigs(s_display, all, 1024, &n);
    for (int i = 0; i < n && !s_config; i++) {
        auto get = [&](EGLint a) { EGLint v = 0; eglGetConfigAttrib(s_display, all[i], a, &v); return v; };
        if (!(get(EGL_RENDERABLE_TYPE) & EGL_OPENGL_ES3_BIT)) continue;
#ifdef __ANDROID__
        if ((get(EGL_SURFACE_TYPE) & (EGL_WINDOW_BIT | EGL_PBUFFER_BIT)) != (EGL_WINDOW_BIT | EGL_PBUFFER_BIT)) continue;
#endif
        if (get(EGL_RED_SIZE) == 8 && get(EGL_GREEN_SIZE) == 8 && get(EGL_BLUE_SIZE) == 8 && get(EGL_ALPHA_SIZE) == 8 &&
            get(EGL_DEPTH_SIZE) == 0 && get(EGL_STENCIL_SIZE) == 0 && get(EGL_SAMPLES) == 0) s_config = all[i];
    }
    if (!s_config) return false;
    const EGLint attr[] = {EGL_CONTEXT_CLIENT_VERSION, 3, EGL_NONE};
    s_context = eglCreateContext(s_display, s_config, EGL_NO_CONTEXT, attr);
    EGLSurface surface = EGL_NO_SURFACE;
#ifdef __ANDROID__
    const EGLint tiny[] = {EGL_WIDTH, 16, EGL_HEIGHT, 16, EGL_NONE};
    surface = eglCreatePbufferSurface(s_display, s_config, tiny);
#endif
    if (s_context == EGL_NO_CONTEXT || !eglMakeCurrent(s_display, surface, surface, s_context)) return false;
    logf("GL: %s, %s", (const char *)glGetString(GL_RENDERER), (const char *)glGetString(GL_VERSION));
    return true;
}

// ---- OpenXR ---------------------------------------------------------------------------------
static XrInstance s_instance;
static XrSystemId s_system;
static XrSession s_session;
static XrSpace s_local, s_head, s_grip[2], s_aim[2];
static XrSwapchain s_chain;
static std::vector<GLuint> s_images;
static int s_texW, s_texH;
static XrSessionState s_state = XR_SESSION_STATE_UNKNOWN;
static bool s_running, s_quit, s_hasPerf, s_hasSharpen;
// Eye buffer size as a multiple of what the runtime recommends. Recommended is well under the panel on every Quest.
static constexpr float kScaleMin = .80f, kScaleStart = 1.25f, kScaleMax = 1.45f;
static int s_recW, s_recH;
static XrTime s_recentreAt;
static XrPath s_hand[2];

static bool check(XrResult r, const char *what) {
    if (XR_SUCCEEDED(r)) return true;
    char name[XR_MAX_RESULT_STRING_SIZE] = "";
    if (s_instance) xrResultToString(s_instance, r, name);
    static int said;
    if (said++ < 60) logf("%s: %s (%d)", what, name, (int)r);
    return false;
}
#define XR(call) check(call, #call)
template <class F> static F proc(const char *name) {
    PFN_xrVoidFunction f = nullptr;
    xrGetInstanceProcAddr(s_instance, name, &f);
    return (F)f;
}
template <class T> static T make(XrStructureType t) { T v; memset(&v, 0, sizeof v); v.type = t; return v; }

static XrActionSet s_set;
static XrAction a_grip, a_aim, a_fire, a_reel, a_stick, a_jump, a_dive, a_route, a_comfort, a_recentre, a_reset, a_index, a_thumb, a_buzz;

static bool openInstance(void *vm, void *activity) {
#ifdef __ANDROID__
    PFN_xrInitializeLoaderKHR initLoader = nullptr;
    if (XR_FAILED(xrGetInstanceProcAddr(XR_NULL_HANDLE, "xrInitializeLoaderKHR", (PFN_xrVoidFunction *)&initLoader)) || !initLoader) return false;
    auto li = make<XrLoaderInitInfoAndroidKHR>(XR_TYPE_LOADER_INIT_INFO_ANDROID_KHR);
    li.applicationVM = vm; li.applicationContext = activity;
    if (!XR(initLoader((XrLoaderInitInfoBaseHeaderKHR *)&li))) return false;
#endif
    uint32_t n = 0;
    if (!XR(xrEnumerateInstanceExtensionProperties(nullptr, 0, &n, nullptr))) return false;
    std::vector<XrExtensionProperties> have(n, make<XrExtensionProperties>(XR_TYPE_EXTENSION_PROPERTIES));
    xrEnumerateInstanceExtensionProperties(nullptr, n, &n, have.data());
    auto has = [&](const char *e) { for (auto &h : have) if (!strcmp(h.extensionName, e)) return true; return false; };
    std::vector<const char *> want = {XR_KHR_OPENGL_ES_ENABLE_EXTENSION_NAME};
#ifdef __ANDROID__
    want.push_back(XR_KHR_ANDROID_CREATE_INSTANCE_EXTENSION_NAME);
#else
    want.push_back(XR_MNDX_EGL_ENABLE_EXTENSION_NAME);
#endif
    for (const char *e : want) if (!has(e)) { logf("the runtime has no %s", e); return false; }
    s_hasPerf = has(XR_EXT_PERFORMANCE_SETTINGS_EXTENSION_NAME);
    if (s_hasPerf) want.push_back(XR_EXT_PERFORMANCE_SETTINGS_EXTENSION_NAME);
    s_hasSharpen = has(XR_FB_COMPOSITION_LAYER_SETTINGS_EXTENSION_NAME);
    if (s_hasSharpen) want.push_back(XR_FB_COMPOSITION_LAYER_SETTINGS_EXTENSION_NAME);
    auto ci = make<XrInstanceCreateInfo>(XR_TYPE_INSTANCE_CREATE_INFO);
#ifdef __ANDROID__
    auto ai = make<XrInstanceCreateInfoAndroidKHR>(XR_TYPE_INSTANCE_CREATE_INFO_ANDROID_KHR);
    ai.applicationVM = vm; ai.applicationActivity = activity;
    ci.next = &ai;
#else
    (void)vm; (void)activity;
#endif
    strcpy(ci.applicationInfo.applicationName, "LINEFALL");
    ci.applicationInfo.applicationVersion = 1;
    ci.applicationInfo.apiVersion = XR_MAKE_VERSION(1, 0, 0);
    ci.enabledExtensionCount = (uint32_t)want.size();
    ci.enabledExtensionNames = want.data();
    if (!XR(xrCreateInstance(&ci, &s_instance))) return false;
    auto ip = make<XrInstanceProperties>(XR_TYPE_INSTANCE_PROPERTIES);
    xrGetInstanceProperties(s_instance, &ip);
    auto gi = make<XrSystemGetInfo>(XR_TYPE_SYSTEM_GET_INFO);
    gi.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY;
    if (!XR(xrGetSystem(s_instance, &gi, &s_system))) return false;
    auto sp = make<XrSystemProperties>(XR_TYPE_SYSTEM_PROPERTIES);
    xrGetSystemProperties(s_instance, s_system, &sp);
    logf("OpenXR: %s, %s", ip.runtimeName, sp.systemName);
    return true;
}

static bool openSession() {
    auto need = proc<PFN_xrGetOpenGLESGraphicsRequirementsKHR>("xrGetOpenGLESGraphicsRequirementsKHR");
    auto gr = make<XrGraphicsRequirementsOpenGLESKHR>(XR_TYPE_GRAPHICS_REQUIREMENTS_OPENGL_ES_KHR);
    if (!need || !XR(need(s_instance, s_system, &gr))) return false;    // the runtime insists on being asked first
    auto si = make<XrSessionCreateInfo>(XR_TYPE_SESSION_CREATE_INFO);
#ifdef __ANDROID__
    auto gb = make<XrGraphicsBindingOpenGLESAndroidKHR>(XR_TYPE_GRAPHICS_BINDING_OPENGL_ES_ANDROID_KHR);
#else
    auto gb = make<XrGraphicsBindingEGLMNDX>(XR_TYPE_GRAPHICS_BINDING_EGL_MNDX);
    gb.getProcAddress = eglGetProcAddress;
#endif
    gb.display = s_display; gb.config = s_config; gb.context = s_context;
    si.next = &gb; si.systemId = s_system;
    if (!XR(xrCreateSession(s_instance, &si, &s_session))) return false;
    auto rs = make<XrReferenceSpaceCreateInfo>(XR_TYPE_REFERENCE_SPACE_CREATE_INFO);
    rs.poseInReferenceSpace.orientation.w = 1;
    rs.referenceSpaceType = XR_REFERENCE_SPACE_TYPE_LOCAL;
    if (!XR(xrCreateReferenceSpace(s_session, &rs, &s_local))) return false;
    rs.referenceSpaceType = XR_REFERENCE_SPACE_TYPE_VIEW;
    if (!XR(xrCreateReferenceSpace(s_session, &rs, &s_head))) return false;

    XrViewConfigurationView vc[2] = {make<XrViewConfigurationView>(XR_TYPE_VIEW_CONFIGURATION_VIEW), make<XrViewConfigurationView>(XR_TYPE_VIEW_CONFIGURATION_VIEW)};
    uint32_t n = 0;
    if (!XR(xrEnumerateViewConfigurationViews(s_instance, s_system, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, 2, &n, vc))) return false;
    uint32_t rw = vc[0].recommendedImageRectWidth, rh = vc[0].recommendedImageRectHeight, mw = vc[0].maxImageRectWidth, mh = vc[0].maxImageRectHeight;
#ifndef __ANDROID__
    if (const char *size = getenv("EYE")) if (sscanf(size, "%ux%u", &rw, &rh) == 2) mw = mh = 8192;   // tests: pretend to be a real headset
#endif
    auto grow = [](uint32_t r, uint32_t m) { uint32_t v = ((uint32_t)(r * kScaleMax) + 7) & ~7u; return v < m ? v : m; };
    s_recW = (int)rw; s_recH = (int)rh;
    s_texW = (int)grow(rw, mw); s_texH = (int)grow(rh, mh);
    int64_t formats[64];
    XR(xrEnumerateSwapchainFormats(s_session, 64, &n, formats));
    bool srgb = false;
    for (uint32_t i = 0; i < n; i++) srgb |= formats[i] == GL_SRGB8_ALPHA8;
    if (!srgb) { logf("no sRGB swapchain format"); return false; }
    auto ci = make<XrSwapchainCreateInfo>(XR_TYPE_SWAPCHAIN_CREATE_INFO);
    ci.usageFlags = XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT | XR_SWAPCHAIN_USAGE_SAMPLED_BIT;
    ci.format = GL_SRGB8_ALPHA8;
    ci.sampleCount = 1; ci.width = (uint32_t)s_texW; ci.height = (uint32_t)s_texH; ci.faceCount = 1; ci.arraySize = 2; ci.mipCount = 1;
    if (!XR(xrCreateSwapchain(s_session, &ci, &s_chain))) return false;
    XR(xrEnumerateSwapchainImages(s_chain, 0, &n, nullptr));
    std::vector<XrSwapchainImageOpenGLESKHR> im(n, make<XrSwapchainImageOpenGLESKHR>(XR_TYPE_SWAPCHAIN_IMAGE_OPENGL_ES_KHR));
    if (!XR(xrEnumerateSwapchainImages(s_chain, n, &n, (XrSwapchainImageBaseHeader *)im.data()))) return false;
    for (auto &i : im) s_images.push_back(i.image);
    logf("eyes: %ux%u recommended, up to %dx%d, %u images", rw, rh, s_texW, s_texH, n);
    return true;
}

static bool openActions() {
    auto path = [](const char *s) { XrPath p = XR_NULL_PATH; XR(xrStringToPath(s_instance, s, &p)); return p; };
    s_hand[0] = path("/user/hand/left"); s_hand[1] = path("/user/hand/right");
    auto sc = make<XrActionSetCreateInfo>(XR_TYPE_ACTION_SET_CREATE_INFO);
    strcpy(sc.actionSetName, "courier"); strcpy(sc.localizedActionSetName, "Courier");
    if (!XR(xrCreateActionSet(s_instance, &sc, &s_set))) return false;
    bool ok = true;
    auto action = [&](XrAction &a, XrActionType t, const char *id, const char *name) {
        auto c = make<XrActionCreateInfo>(XR_TYPE_ACTION_CREATE_INFO);
        c.actionType = t; strcpy(c.actionName, id); strcpy(c.localizedActionName, name);
        c.countSubactionPaths = 2; c.subactionPaths = s_hand;
        ok &= XR(xrCreateAction(s_set, &c, &a));
    };
    action(a_grip, XR_ACTION_TYPE_POSE_INPUT, "hand", "Hand");
    action(a_aim, XR_ACTION_TYPE_POSE_INPUT, "aim", "Launcher aim");
    action(a_fire, XR_ACTION_TYPE_FLOAT_INPUT, "fire", "Fire and hold the cable");
    action(a_reel, XR_ACTION_TYPE_FLOAT_INPUT, "reel", "Reel in");
    action(a_stick, XR_ACTION_TYPE_VECTOR2F_INPUT, "stick", "Run and turn");
    action(a_jump, XR_ACTION_TYPE_BOOLEAN_INPUT, "jump", "Jump");
    action(a_dive, XR_ACTION_TYPE_BOOLEAN_INPUT, "dive", "Tuck and dive");
    action(a_route, XR_ACTION_TYPE_BOOLEAN_INPUT, "route", "Next route");
    action(a_comfort, XR_ACTION_TYPE_BOOLEAN_INPUT, "comfort", "Comfort view");
    action(a_recentre, XR_ACTION_TYPE_BOOLEAN_INPUT, "recentre", "Recentre");
    action(a_reset, XR_ACTION_TYPE_BOOLEAN_INPUT, "reset", "Back to the last hoop");
    action(a_index, XR_ACTION_TYPE_BOOLEAN_INPUT, "index_touch", "Index finger on the trigger");
    action(a_thumb, XR_ACTION_TYPE_BOOLEAN_INPUT, "thumb_touch", "Thumb down");
    action(a_buzz, XR_ACTION_TYPE_VIBRATION_OUTPUT, "buzz", "Cable feel");
    if (!ok) return false;
    struct Bind { XrAction a; const char *p; };
    auto suggest = [&](const char *profile, std::vector<Bind> b) {
        std::vector<XrActionSuggestedBinding> s;
        for (const Bind &x : b) s.push_back({x.a, path(x.p)});
        auto pb = make<XrInteractionProfileSuggestedBinding>(XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING);
        pb.interactionProfile = path(profile);
        pb.countSuggestedBindings = (uint32_t)s.size(); pb.suggestedBindings = s.data();
        return XR(xrSuggestInteractionProfileBindings(s_instance, &pb));
    };
#define L "/user/hand/left/"
#define R "/user/hand/right/"
    ok &= suggest("/interaction_profiles/oculus/touch_controller", {
        {a_grip, L "input/grip/pose"}, {a_grip, R "input/grip/pose"}, {a_aim, L "input/aim/pose"}, {a_aim, R "input/aim/pose"},
        {a_fire, L "input/trigger/value"}, {a_fire, R "input/trigger/value"}, {a_reel, L "input/squeeze/value"}, {a_reel, R "input/squeeze/value"},
        {a_stick, L "input/thumbstick"}, {a_stick, R "input/thumbstick"}, {a_jump, R "input/a/click"}, {a_dive, R "input/b/click"},
        {a_route, L "input/x/click"}, {a_comfort, L "input/y/click"}, {a_reset, L "input/thumbstick/click"}, {a_recentre, R "input/thumbstick/click"},
        {a_index, L "input/trigger/touch"}, {a_index, R "input/trigger/touch"},
        {a_thumb, L "input/thumbstick/touch"}, {a_thumb, R "input/thumbstick/touch"}, {a_thumb, L "input/x/touch"}, {a_thumb, L "input/y/touch"},
        {a_thumb, R "input/a/touch"}, {a_thumb, R "input/b/touch"}, {a_thumb, L "input/thumbrest/touch"}, {a_thumb, R "input/thumbrest/touch"},
        {a_buzz, L "output/haptic"}, {a_buzz, R "output/haptic"}});
    ok &= suggest("/interaction_profiles/khr/simple_controller", {
        {a_grip, L "input/grip/pose"}, {a_grip, R "input/grip/pose"}, {a_aim, L "input/aim/pose"}, {a_aim, R "input/aim/pose"},
        {a_fire, L "input/select/click"}, {a_fire, R "input/select/click"}, {a_route, L "input/menu/click"}, {a_jump, R "input/menu/click"},
        {a_buzz, L "output/haptic"}, {a_buzz, R "output/haptic"}});
#undef L
#undef R
    if (!ok) return false;
    for (int i = 0; i < 2; i++) {
        auto c = make<XrActionSpaceCreateInfo>(XR_TYPE_ACTION_SPACE_CREATE_INFO);
        c.subactionPath = s_hand[i]; c.poseInActionSpace.orientation.w = 1;
        c.action = a_grip;
        ok &= XR(xrCreateActionSpace(s_session, &c, &s_grip[i]));
        c.action = a_aim;
        ok &= XR(xrCreateActionSpace(s_session, &c, &s_aim[i]));
    }
    auto at = make<XrSessionActionSetsAttachInfo>(XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO);
    at.countActionSets = 1; at.actionSets = &s_set;
    return ok && XR(xrAttachSessionActionSets(s_session, &at));
}

static void events() {
    for (;;) {
        auto e = make<XrEventDataBuffer>(XR_TYPE_EVENT_DATA_BUFFER);
        if (xrPollEvent(s_instance, &e) != XR_SUCCESS) return;
        if (e.type == XR_TYPE_EVENT_DATA_INSTANCE_LOSS_PENDING) s_quit = true;
        if (e.type == XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING) {
            const auto *c = (const XrEventDataReferenceSpaceChangePending *)&e;
            if (c->referenceSpaceType == XR_REFERENCE_SPACE_TYPE_LOCAL) s_recentreAt = c->changeTime > 0 ? c->changeTime : 1;
        }
        if (e.type != XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED) continue;
        s_state = ((const XrEventDataSessionStateChanged *)&e)->state;
        logf("session state %d", (int)s_state);
        if (s_state == XR_SESSION_STATE_READY) {
            auto b = make<XrSessionBeginInfo>(XR_TYPE_SESSION_BEGIN_INFO);
            b.primaryViewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO;
            s_running = XR(xrBeginSession(s_session, &b));
            if (s_running && s_hasPerf)
                if (auto set = proc<PFN_xrPerfSettingsSetPerformanceLevelEXT>("xrPerfSettingsSetPerformanceLevelEXT")) {
                    set(s_session, XR_PERF_SETTINGS_DOMAIN_CPU_EXT, XR_PERF_SETTINGS_LEVEL_SUSTAINED_HIGH_EXT);
                    set(s_session, XR_PERF_SETTINGS_DOMAIN_GPU_EXT, XR_PERF_SETTINGS_LEVEL_SUSTAINED_HIGH_EXT);
                }
        } else if (s_state == XR_SESSION_STATE_STOPPING) {
            s_running = false;
            XR(xrEndSession(s_session));
        } else if (s_state == XR_SESSION_STATE_EXITING || s_state == XR_SESSION_STATE_LOSS_PENDING) s_quit = true;
    }
}

// ---- input ----------------------------------------------------------------------------------
static V3 vec(const XrVector3f &v) { return {v.x, v.y, v.z}; }
static Quat quat(const XrQuaternionf &q) { return {q.x, q.y, q.z, q.w}; }
static bool locate(XrSpace s, XrTime t, V3 &p, Quat &q) {
    auto l = make<XrSpaceLocation>(XR_TYPE_SPACE_LOCATION);
    const XrSpaceLocationFlags all = XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_ORIENTATION_VALID_BIT;
    if (XR_FAILED(xrLocateSpace(s, s_local, t, &l)) || (l.locationFlags & all) != all) return false;
    p = vec(l.pose.position); q = quat(l.pose.orientation);
    return true;
}
static float analog(XrAction a, int hand) {
    auto g = make<XrActionStateGetInfo>(XR_TYPE_ACTION_STATE_GET_INFO);
    auto s = make<XrActionStateFloat>(XR_TYPE_ACTION_STATE_FLOAT);
    g.action = a; g.subactionPath = s_hand[hand];
    return XR_SUCCEEDED(xrGetActionStateFloat(s_session, &g, &s)) && s.isActive ? s.currentState : 0;
}
static bool button(XrAction a, int hand) {
    auto g = make<XrActionStateGetInfo>(XR_TYPE_ACTION_STATE_GET_INFO);
    auto s = make<XrActionStateBoolean>(XR_TYPE_ACTION_STATE_BOOLEAN);
    g.action = a; g.subactionPath = s_hand[hand];
    return XR_SUCCEEDED(xrGetActionStateBoolean(s_session, &g, &s)) && s.isActive && s.currentState;
}
static void stick(int hand, float &x, float &y) {
    auto g = make<XrActionStateGetInfo>(XR_TYPE_ACTION_STATE_GET_INFO);
    auto s = make<XrActionStateVector2f>(XR_TYPE_ACTION_STATE_VECTOR2F);
    g.action = a_stick; g.subactionPath = s_hand[hand];
    const bool ok = XR_SUCCEEDED(xrGetActionStateVector2f(s_session, &g, &s)) && s.isActive;
    x = ok ? s.currentState.x : 0; y = ok ? s.currentState.y : 0;
}

// The grip pose has its x axis through the palm and -z along the handle to the thumb. The glove has
// -z along the fingers and +y out of the back of the hand; a handle sits about 15 degrees off square.
static Quat gloveFromGrip(Quat grip, int hand) {
    static const Quat turn[2] = {{-.5f, .5f, .5f, .5f}, {-.5f, -.5f, -.5f, .5f}};
    return grip * axisAngle({1, 0, 0}, .26f) * turn[hand];
}

static void readHands(Controls &c, XrTime t) {
    auto held = [](bool was, float v) { return v > (was ? .30f : .50f); };
    for (int i = 0; i < 2; i++) {
        V3 p, ap; Quat q, aq;
        if (locate(s_grip[i], t, p, q)) {              // out of the cameras' sight the last pose stays
            c.handPos[i] = p;
            c.handRot[i] = gloveFromGrip(q, i);
            c.aimRot[i] = locate(s_aim[i], t, ap, aq) ? aq : q;
            c.tracked[i] = true;
        }
        const float pull = analog(a_fire, i), squeeze = analog(a_reel, i);
        c.fire[i] = held(c.fire[i], pull);
        c.reel[i] = held(c.reel[i], squeeze);
        float *f = c.curl[i];
        f[0] = button(a_thumb, i) ? .52f : .12f;
        f[1] = pull > .02f || button(a_index, i) ? mixf(.40f, .84f, pull) : .10f;
        f[2] = mixf(.62f, .90f, squeeze); f[3] = mixf(.66f, .92f, squeeze); f[4] = mixf(.68f, .92f, squeeze);
    }
    float unused;
    stick(0, c.moveX, c.moveY);
    stick(1, c.turn, unused);
    c.jump = button(a_jump, 1); c.dive = button(a_dive, 1);
    c.nextRoute = button(a_route, 0); c.comfort = button(a_comfort, 0);
    c.recentre = button(a_recentre, 1); c.respawn = button(a_reset, 0);
}

static void buzz(const float level[2]) {
    static bool on[2];
    for (int i = 0; i < 2; i++) {
        auto h = make<XrHapticActionInfo>(XR_TYPE_HAPTIC_ACTION_INFO);
        h.action = a_buzz; h.subactionPath = s_hand[i];
        if (level[i] > .04f) {
            auto v = make<XrHapticVibration>(XR_TYPE_HAPTIC_VIBRATION);
            v.amplitude = clampf(level[i], 0, 1); v.duration = 30000000; v.frequency = XR_FREQUENCY_UNSPECIFIED;
            xrApplyHapticFeedback(s_session, &h, (const XrHapticBaseHeader *)&v);
            on[i] = true;
        } else if (on[i]) { xrStopHapticFeedback(s_session, &h); on[i] = false; }
    }
}

// ---- sharpness: as many pixels as the GPU can draw in time ------------------------------------
struct Sharpness {
    float scale = kScaleStart, gpuMs = 0;
    GLuint q[4] = {};
    int head = 0, waiting = 0, frames = 0, late = 0, samples = 0;
    double sum = 0;
    bool timer = false, open = false;
    void init() {
        GLint n = 0;
        glGetIntegerv(GL_NUM_EXTENSIONS, &n);
        for (int i = 0; i < n; i++) timer |= !strcmp((const char *)glGetStringi(GL_EXTENSIONS, i), "GL_EXT_disjoint_timer_query");
        if (timer) glGenQueries(4, q);
    }
    void begin() { if ((open = timer && waiting < 4)) glBeginQuery(GL_TIME_ELAPSED_EXT, q[head]); }
    void end(float periodMs, bool missed) {
        if (open) { glEndQuery(GL_TIME_ELAPSED_EXT); head = (head + 1) & 3; waiting++; }
        while (waiting) {
            const GLuint id = q[(head - waiting) & 3];
            GLuint ready = 0, ns = 0;
            glGetQueryObjectuiv(id, GL_QUERY_RESULT_AVAILABLE, &ready);
            if (!ready) break;
            glGetQueryObjectuiv(id, GL_QUERY_RESULT, &ns);
            waiting--;
            GLint broken = 0;
            glGetIntegerv(GL_GPU_DISJOINT_EXT, &broken);
            if (!broken && ns > 200000 && ns < 200000000) { sum += ns * 1e-6; samples++; }
        }
        late += missed;
        if (++frames < 36) return;
        gpuMs = samples ? (float)(sum / samples) : 0;
        const float budget = periodMs * .72f;
        if (gpuMs > budget) scale *= maxf(.85f, sqrtf(budget / gpuMs));
        else if (late > 7) scale -= .06f;
        else if (gpuMs > 0 && late == 0 && gpuMs * (scale + .04f) * (scale + .04f) / (scale * scale) < budget * .9f) scale += .04f;
        scale = clampf(scale, kScaleMin, kScaleMax);
        frames = late = samples = 0; sum = 0;
    }
};

// ---- sound ----------------------------------------------------------------------------------
static std::atomic<bool> s_sound{false};
#ifdef __ANDROID__
static AAudioStream *s_stream;
static std::atomic<bool> s_reopen{false};
static aaudio_data_callback_result_t onAudio(AAudioStream *, void *, void *out, int32_t frames) {
    if (s_sound) g_audio.fill((int16_t *)out, frames);
    else memset(out, 0, (size_t)frames * 4);
    return AAUDIO_CALLBACK_RESULT_CONTINUE;
}
static void onAudioError(AAudioStream *, void *, aaudio_result_t) { s_reopen = true; }
static void openAudio() {
    if (s_stream) { AAudioStream_close(s_stream); s_stream = nullptr; }
    AAudioStreamBuilder *b = nullptr;
    if (AAudio_createStreamBuilder(&b) != AAUDIO_OK) return;
    AAudioStreamBuilder_setFormat(b, AAUDIO_FORMAT_PCM_I16);
    AAudioStreamBuilder_setChannelCount(b, 2);
    AAudioStreamBuilder_setSampleRate(b, 48000);
    AAudioStreamBuilder_setPerformanceMode(b, AAUDIO_PERFORMANCE_MODE_LOW_LATENCY);
    AAudioStreamBuilder_setUsage(b, AAUDIO_USAGE_GAME);
    AAudioStreamBuilder_setDataCallback(b, onAudio, nullptr);
    AAudioStreamBuilder_setErrorCallback(b, onAudioError, nullptr);
    aaudio_result_t r = AAudioStreamBuilder_openStream(b, &s_stream);
    if (r == AAUDIO_OK) r = AAudioStream_requestStart(s_stream);
    AAudioStreamBuilder_delete(b);
    logf("audio: %s", AAudio_convertResultToText(r));
}
#endif

// ---- frames ---------------------------------------------------------------------------------
#ifndef __ANDROID__
static void shot(GLuint tex, int w, int h, const char *file) {   // both eyes side by side, for tests
    GLuint f;
    std::vector<uint8_t> px((size_t)w * h * 4), out((size_t)w * h * 6);
    glGenFramebuffers(1, &f);
    glBindFramebuffer(GL_READ_FRAMEBUFFER, f);
    for (int e = 0; e < 2; e++) {
        glFramebufferTextureLayer(GL_READ_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, tex, 0, e);
        glReadPixels(0, 0, w, h, GL_RGBA, GL_UNSIGNED_BYTE, px.data());
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) memcpy(&out[((size_t)(h - 1 - y) * 2 * w + e * w + x) * 3], &px[((size_t)y * w + x) * 4], 3);
    }
    glDeleteFramebuffers(1, &f);
    if (FILE *o = fopen(file, "wb")) { fprintf(o, "P6 %d %d 255\n", 2 * w, h); fwrite(out.data(), 1, out.size(), o); fclose(o); }
}
#endif

static void frame() {
    static Controls c;
    static Sharpness sharp;
    static XrTime last;
    static int tracked, count, missed;
    static double report;
    if (!count++) sharp.init();
    auto fs = make<XrFrameState>(XR_TYPE_FRAME_STATE);
    auto fw = make<XrFrameWaitInfo>(XR_TYPE_FRAME_WAIT_INFO);
    if (!XR(xrWaitFrame(s_session, &fw, &fs))) { usleep(5000); return; }
    auto fb = make<XrFrameBeginInfo>(XR_TYPE_FRAME_BEGIN_INFO);
    if (!XR(xrBeginFrame(s_session, &fb))) return;
    const XrTime t = fs.predictedDisplayTime;
    const bool focused = s_state == XR_SESSION_STATE_FOCUSED;
    s_sound = focused;

    XrView view[2] = {make<XrView>(XR_TYPE_VIEW), make<XrView>(XR_TYPE_VIEW)};
    auto vs = make<XrViewState>(XR_TYPE_VIEW_STATE);
    auto vl = make<XrViewLocateInfo>(XR_TYPE_VIEW_LOCATE_INFO);
    vl.viewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO; vl.displayTime = t; vl.space = s_local;
    uint32_t n = 0;
    const XrViewStateFlags all = XR_VIEW_STATE_POSITION_VALID_BIT | XR_VIEW_STATE_ORIENTATION_VALID_BIT;
    V3 hp; Quat hq;
    const bool posed = XR_SUCCEEDED(xrLocateViews(s_session, &vl, &vs, 2, &n, view)) && (vs.viewStateFlags & all) == all && locate(s_head, t, hp, hq);

    const float period = fs.predictedDisplayPeriod * 1e-9f;
    float dt = last ? (t - last) * 1e-9f : period;
    const bool late = last && dt > period * 1.5f;
    last = t;
    missed += late;
    if (posed) {
        c.headPos = hp; c.headRot = hq;
        if (focused) {
            XrActiveActionSet as{s_set, XR_NULL_PATH};
            auto sy = make<XrActionsSyncInfo>(XR_TYPE_ACTIONS_SYNC_INFO);
            sy.countActiveActionSets = 1; sy.activeActionSets = &as;
            XR(xrSyncActions(s_session, &sy));
            readHands(c, t);
            tracked++;
            c.faceForward = tracked == 8;                 // once the first poses have settled, look at the start board
            if (tracked <= 8) c.recentre = tracked == 8;
            if (s_recentreAt && t >= s_recentreAt) { s_recentreAt = 0; c.recentre = true; }
        }
        // Paused behind the system menu: the world holds still, only the head moves.
        g_game.update(focused ? dt : 0, c);
        buzz(focused ? g_game.haptic : (const float[2]){0, 0});
    }

    auto fe = make<XrFrameEndInfo>(XR_TYPE_FRAME_END_INFO);
    fe.displayTime = t; fe.environmentBlendMode = XR_ENVIRONMENT_BLEND_MODE_OPAQUE;
    auto layer = make<XrCompositionLayerProjection>(XR_TYPE_COMPOSITION_LAYER_PROJECTION);
    auto filter = make<XrCompositionLayerSettingsFB>(XR_TYPE_COMPOSITION_LAYER_SETTINGS_FB);
    filter.layerFlags = XR_COMPOSITION_LAYER_SETTINGS_QUALITY_SHARPENING_BIT_FB;
    XrCompositionLayerProjectionView pv[2];
    const XrCompositionLayerBaseHeader *layers[1] = {(const XrCompositionLayerBaseHeader *)&layer};
    if (posed && fs.shouldRender) {
        const int w = std::min(s_texW, (int)(s_recW * sharp.scale) & ~7), h = std::min(s_texH, (int)(s_recH * sharp.scale) & ~7);
        uint32_t i = 0;
        auto ac = make<XrSwapchainImageAcquireInfo>(XR_TYPE_SWAPCHAIN_IMAGE_ACQUIRE_INFO);
        auto wa = make<XrSwapchainImageWaitInfo>(XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO);
        wa.timeout = XR_INFINITE_DURATION;
        if (XR(xrAcquireSwapchainImage(s_chain, &ac, &i)) && XR(xrWaitSwapchainImage(s_chain, &wa))) {
            EyeView e[2];
            for (int k = 0; k < 2; k++) {
                V3 wp; Quat wq;
                g_game.eyeToWorld(vec(view[k].pose.position), quat(view[k].pose.orientation), wp, wq);
                const XrFovf &f = view[k].fov;
                e[k] = {wp, wq, -tanf(f.angleLeft), tanf(f.angleRight), tanf(f.angleUp), -tanf(f.angleDown), nullptr, 0};
                pv[k] = make<XrCompositionLayerProjectionView>(XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW);
                pv[k].pose = view[k].pose; pv[k].fov = f;
                pv[k].subImage.swapchain = s_chain;
                pv[k].subImage.imageRect = {{0, 0}, {w, h}};
                pv[k].subImage.imageArrayIndex = (uint32_t)k;
            }
            HandDraw hands[2];
            for (int k = 0; k < 2; k++) {
                hands[k].show = focused;                  // the system draws its own controllers over a paused game
                poseHand(g_game.handPose(k), k, hands[k].bones);
            }
            sharp.begin();
            g_render.render(s_images[i], s_texW, s_texH, w, h, e, g_game.scene(), hands, g_game.vignette(), g_game.time());
            sharp.end(period * 1e3f, late);
            if (g_render.error[0]) { logf("renderer: %s", g_render.error); s_quit = true; }
#ifndef __ANDROID__
            const char *dir = getenv("SHOT");
            if (dir && count % 45 == 0) { char name[512]; snprintf(name, sizeof name, "%s/xr%04d.ppm", dir, count); shot(s_images[i], w, h, name); }
#endif
            glFlush();
            auto re = make<XrSwapchainImageReleaseInfo>(XR_TYPE_SWAPCHAIN_IMAGE_RELEASE_INFO);
            XR(xrReleaseSwapchainImage(s_chain, &re));
            layer.space = s_local; layer.viewCount = 2; layer.views = pv;
            if (s_hasSharpen) layer.next = &filter;
            fe.layerCount = 1; fe.layers = layers;
        }
    }
    XR(xrEndFrame(s_session, &fe));
    report += dt;
    if (report > 5) {
        logf("%.0f Hz, %d missed, GPU %.1f ms, %dx%d per eye (x%.2f), hands %d %d, GL 0x%x", 1 / period, missed, sharp.gpuMs,
             (int)(s_recW * sharp.scale) & ~7, (int)(s_recH * sharp.scale) & ~7, sharp.scale, c.tracked[0], c.tracked[1], glGetError());
        report = 0; missed = 0;
    }
}

static bool start(void *vm, void *activity) {
    if (!openInstance(vm, activity)) { logf("OpenXR did not start"); return false; }
    if (!openGl()) { logf("OpenGL ES 3 did not start (EGL 0x%x)", eglGetError()); return false; }
    if (!openSession() || !openActions()) { logf("the VR session did not start"); return false; }
    g_game.audio = &g_audio;
    g_game.meshHands = g_game.touchBoard = true;
    g_game.init(7);
    if (!g_render.init(g_game.city, 4)) { logf("renderer: %s", g_render.error); return false; }
    logf("LINEFALL ready, %d samples per pixel", g_render.samples());
    return true;
}
static void stop() {
    if (s_session) xrDestroySession(s_session);
    if (s_instance) xrDestroyInstance(s_instance);
}

#ifdef __ANDROID__
void android_main(android_app *app) {
    JNIEnv *env = nullptr;
    app->activity->vm->AttachCurrentThread(&env, nullptr);
    prctl(PR_SET_NAME, (long)"LINEFALL", 0, 0, 0);
    bool ok = start(app->activity->vm, app->activity->clazz), asked = false;
    if (ok) openAudio();
    while (!app->destroyRequested) {
        android_poll_source *src = nullptr;
        // Sleep in the looper while there is no session to draw for.
        while (ALooper_pollOnce(s_running && !s_quit ? 0 : 20, nullptr, nullptr, (void **)&src) >= 0) if (src) src->process(app, src);
        if (ok) events();
        if ((!ok || s_quit) && !asked) { asked = true; ANativeActivity_finish(app->activity); }
        if (s_reopen.exchange(false)) openAudio();
        if (ok && s_running && !s_quit) frame();
        else s_sound = false;
    }
    s_sound = false;
    if (s_stream) AAudioStream_close(s_stream);
    stop();
    app->activity->vm->DetachCurrentThread();
    _exit(0);                                             // statics do not survive a second start in the same process
}
#else
int main() {                                              // test build: FRAMES=n stops, SHOT=dir saves pictures
    if (!start(nullptr, nullptr)) return 1;
    const int limit = getenv("FRAMES") ? atoi(getenv("FRAMES")) : 0;
    for (int i = 0; !s_quit && (!limit || i < limit);) {
        events();
        if (s_running) { frame(); i++; } else usleep(20000);
    }
    stop();
    return s_quit;
}
#endif
