using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace Duskline
{
    /// The one component in the scene. Reads the headset (or mouse and keyboard when there is none), runs the game
    /// once a frame, and hands the headset the freshest head pose right before drawing.
    [DefaultExecutionOrder(-100)]
    public class Main : MonoBehaviour
    {
        readonly Inputs _in = new Inputs();
        Game _game; Camera _cam;
        InputDevice _head; readonly InputDevice[] _hand = new InputDevice[2];
        readonly List<XRDisplaySubsystem> _eyes = new List<XRDisplaySubsystem>();
        bool _greeted, _met, _floor, _held; float _seen, _owed, _rate; float _spent; int _slow, _count, _step; bool _told;

        static readonly InputFeatureUsage<Vector3> AimPos = new InputFeatureUsage<Vector3>("PointerPosition");
        static readonly InputFeatureUsage<Quaternion> AimRot = new InputFeatureUsage<Quaternion>("PointerRotation");

        void Awake()
        {
            QualitySettings.vSyncCount = 1;                              // a headset keeps its own time and ignores this
            QualitySettings.skinWeights = SkinWeights.FourBones;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);        // one pair of eyes, one pair of ears
            var eye = new GameObject("Eyes") { tag = "MainCamera" };
            _cam = eye.AddComponent<Camera>(); eye.AddComponent<AudioListener>();
            _cam.nearClipPlane = 0.04f; _cam.farClipPlane = 4500f; _cam.fieldOfView = 78f;
            _cam.allowHDR = false; _cam.allowMSAA = true; _cam.useOcclusionCulling = false; _cam.clearFlags = CameraClearFlags.Skybox;
            FindHeadset();
            _game = new Game(transform, _cam, _in) { buzz = Buzz, quit = Quit, wait = true };
#if UNITY_EDITOR || UNITY_STANDALONE
            Fight.trace = s => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "Duskline hands: {0}", s);                    // what real hands do, to set the limits by
#endif
            if (Link.READY) Ears(true);
            Quality(FirstStep());
            Resources.UnloadUnusedAssets(); System.GC.Collect();         // what it took to build the city is not needed any more
        }

        void OnEnable() { Application.onBeforeRender += Late; }
        void OnDisable() { Application.onBeforeRender -= Late; }
        void OnDestroy() { if (_game != null) _game.Close(); Ears(false); }
        void OnApplicationFocus(bool on) { if (_in.headset && !Application.isEditor) _in.focus = on; }
        void OnApplicationPause(bool off) { if (!Application.isEditor) _in.focus = !off; }

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _ears;
        /// Headsets drop messages meant for everyone on the Wi-Fi unless a game asks for them. That is how friends find each other.
        void Ears(bool on)
        {
            try
            {
                if (!on) { _ears?.Call("release"); _ears = null; return; }
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity")) using (var wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi"))
                { _ears = wifi.Call<AndroidJavaObject>("createMulticastLock", "Duskline"); _ears.Call("setReferenceCounted", false); _ears.Call("acquire"); }
            }
            catch (System.Exception e) { Debug.LogWarning("Duskline: no Wi-Fi lock, friends may be hard to find: " + e.Message); }
        }
#else
        static void Ears(bool on) { }
#endif

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
#if UNITY_EDITOR || UNITY_STANDALONE
            Paced();
#endif
            FindHeadset();
            if (_in.headset) { ReadHeadset(); dt = Even(dt); }
            else { ReadDesk(); if (!_met && !Application.isMobilePlatform && Time.timeSinceLevelLoad > 1.5f) { _met = true; _game.Greet(); } }       // no headset turned up
            _game.Tick(Mathf.Clamp(dt, 0.001f, 0.05f));
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        readonly List<float> _times = new List<float>();
        /// How even the frames of a fight were, told once it is over: what "smooth" is, in numbers.
        void Paced()
        {
            if (_game.fight.On && !_game.Paused) { _times.Add(Time.unscaledDeltaTime * 1000f); return; } if (_times.Count < 200) { _times.Clear(); return; }
            float hz = XRDevice.refreshRate > 1f ? XRDevice.refreshRate : 72f, all = 0f; int late = 0; foreach (float t in _times) { all += t; if (t > 1500f / hz) late++; } _times.Sort();
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "Duskline frames: {0}", $"{_times.Count} in {all / 1000f:0} s at {hz:0} Hz, average {all / _times.Count:0.0} ms, 99 of 100 under {_times[_times.Count * 99 / 100]:0.0}, worst {_times[_times.Count - 1]:0}, late {late}"); _times.Clear();
        }
#endif

        // --- headset --------------------------------------------------------------------------------------------------

        void FindHeadset()
        {
            if (!_head.isValid) _head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!_head.isValid || _in.headset) return;
            _in.headset = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        void ReadHeadset()
        {
            if (!_floor)
            {
                // Heights are measured from your real floor.
                var all = new List<XRInputSubsystem>(); SubsystemManager.GetSubsystems(all);
                foreach (XRInputSubsystem s in all) _floor |= s.running && s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
#if UNITY_6000_0_OR_NEWER
                SubsystemManager.GetSubsystems(_eyes);
#endif
                if (_floor) Quality(_step);                               // now that there is a display to tell
            }
            if (Head(out Vector3 p, out Quaternion q))
            {
                _in.headPos = p; _in.headRot = q; _seen += Time.unscaledDeltaTime;
                if (!_greeted && _seen > 0.6f) { _greeted = true; _game.Greet(); }       // by now we know which way you face
            }
            for (int i = 0; i < 2; i++)
            {
                if (!_hand[i].isValid) _hand[i] = InputDevices.GetDeviceAtXRNode(i == 0 ? XRNode.LeftHand : XRNode.RightHand);
                InputDevice d = _hand[i]; var pad = new Pad();
                if (d.isValid && d.TryGetFeatureValue(CommonUsages.devicePosition, out pad.pos) && d.TryGetFeatureValue(CommonUsages.deviceRotation, out pad.rot))
                {
                    pad.live = !d.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked;
                    pad.aims = d.TryGetFeatureValue(AimPos, out pad.aimPos) && d.TryGetFeatureValue(AimRot, out pad.aimRot);
                    d.TryGetFeatureValue(CommonUsages.trigger, out pad.trigger); d.TryGetFeatureValue(CommonUsages.grip, out pad.squeeze);
                    d.TryGetFeatureValue(CommonUsages.primary2DAxis, out pad.stick); d.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out pad.click);
                    d.TryGetFeatureValue(CommonUsages.primaryButton, out pad.a); d.TryGetFeatureValue(CommonUsages.secondaryButton, out pad.b); d.TryGetFeatureValue(CommonUsages.menuButton, out pad.menu);
                    d.TryGetFeatureValue(CommonUsages.primaryTouch, out bool x); d.TryGetFeatureValue(CommonUsages.secondaryTouch, out bool y); d.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool z);
                    pad.thumb = x || y || z;
                }
                _in.pads[i] = pad;
            }
        }

        bool Head(out Vector3 p, out Quaternion q)
        {
            q = Quaternion.identity; p = Vector3.zero;
            if (!_head.isValid) return false;
            if (_head.TryGetFeatureValue(CommonUsages.centerEyePosition, out p) && _head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out q)) return true;
            return _head.TryGetFeatureValue(CommonUsages.devicePosition, out p) && _head.TryGetFeatureValue(CommonUsages.deviceRotation, out q);
        }

        void Late()
        {
            if (!_in.headset || _game == null || !Head(out Vector3 p, out Quaternion q)) return;
            _game.LateHead(p, q);
            for (int i = 0; i < 2; i++) if (_in.pads[i].live && _hand[i].TryGetFeatureValue(CommonUsages.devicePosition, out p) && _hand[i].TryGetFeatureValue(CommonUsages.deviceRotation, out q)) _game.LateHand(i, p, q);
        }

        void Buzz(int hand, float level, float ms) { if (_hand[hand].isValid) _hand[hand].SendHapticImpulse(0, level, ms / 1000f); }

        // What each step looks like: the city behind the windows and in the mirrors, how far fine shapes reach, picture size, how much softer the edges of the view are.
        // The first two are hard to tell apart. The later ones are only for a headset that cannot keep up.
        static readonly (float rooms, float detail, float scale, float edges)[] Steps = { (1f, 1f, 1f, 0.6f), (0.5f, 0.85f, 1f, 0.8f), (0.5f, 0.75f, 0.9f, 1f), (0.5f, 0.65f, 0.8f, 1f), (0f, 0.6f, 0.75f, 1f) };

        void Quality(int step)
        {
            _step = step; var q = Steps[step];
            Shader.SetGlobalFloat("_Rooms", q.rooms); Sight.Detail = q.detail; Sight.Again();
#if UNITY_6000_0_OR_NEWER
            foreach (XRDisplaySubsystem d in _eyes) if (d.running) d.foveatedRenderingLevel = q.edges;
#endif
            // In the editor this would change the asset on disk.
            if (!Application.isEditor && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp && urp.renderScale != q.scale) urp.renderScale = q.scale;
        }

        /// Quest 3 and 3S have an Adreno 740, Quest 2 and Pro an Adreno 650.
        static int FirstStep()
        {
            string chip = SystemInfo.graphicsDeviceName; int at = chip.IndexOf("Adreno", System.StringComparison.Ordinal), n = 0;
            if (at >= 0) foreach (char c in chip.Substring(at)) if (char.IsDigit(c)) n = n * 10 + (c - '0');
            return n == 0 || n >= 700 ? 0 : n >= 600 ? 1 : 2;
        }

        /// The display shows frames at an exact beat; the measured time wobbles around it. Stepping by whole beats
        /// keeps the city from shivering at speed.
        float Even(float dt)
        {
            if (_rate < 50f) { SubsystemManager.GetSubsystems(_eyes); foreach (XRDisplaySubsystem d in _eyes) if (d.running && d.TryGetDisplayRefreshRate(out float hz)) _rate = hz; }
            if (_rate < 50f) return dt;
            float beat = 1f / _rate; _owed = Mathf.Clamp(_owed + dt, 0f, 0.1f);
            int n = Mathf.Clamp(Mathf.RoundToInt(_owed / beat), 1, 4); _owed -= n * beat;
            if (dt > beat * 1.5f) _slow++;
            _spent += dt;
            if (++_count >= 360)
            {
                bool late = _slow > 30, settled = Time.timeSinceLevelLoad > 12f;
                if (!_told && settled || late) { _told = settled; Debug.Log($"Duskline: {_count / _spent:0} frames a second of {_rate:0}, {_slow} of {_count} late, quality step {_step}"); }
                if (late && settled && _step < Steps.Length - 1) Quality(_step + 1);
                _count = 0; _slow = 0; _spent = 0f;
            }
            return n * beat;
        }

        // --- mouse and keyboard -----------------------------------------------------------------------------------------

        void ReadDesk()
        {
            bool free = _game.Paused, was = _held; bool press, other, esc; Vector2 at;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current; Mouse m = Mouse.current;
            if (k == null || m == null) return;
            float X(Key a, Key b) => (k[a].isPressed ? 1f : 0f) - (k[b].isPressed ? 1f : 0f);
            _in.walk = new Vector2(X(Key.D, Key.A), X(Key.W, Key.S)); _in.space = k.spaceKey.isPressed; _in.reel = k.leftShiftKey.isPressed; _in.punch = k.eKey.isPressed; _in.yank = k.qKey.isPressed; _in.leave = k.fKey.isPressed; _in.dive = k.cKey.isPressed; _in.glide = k.gKey.isPressed; _in.flow = k.tKey.isPressed; _in.spin = new Vector2(X(Key.RightArrow, Key.LeftArrow), X(Key.UpArrow, Key.DownArrow)); _in.slow = k.rKey.isPressed; _in.grab = k.xKey.isPressed; _in.crouch = k.leftCtrlKey.isPressed; _in.sweep = k.zKey.isPressed; _in.clash = k.bKey.isPressed; _in.tool = k.digit1Key.isPressed ? 1 : k.digit2Key.isPressed ? 2 : k.digit3Key.isPressed ? 3 : k.digit4Key.isPressed ? 4 : 0;
            _in.view = k.vKey.isPressed; esc = k.escapeKey.isPressed; _in.menu = k.mKey.isPressed || k.tabKey.isPressed || esc;
            press = m.leftButton.isPressed; other = m.rightButton.isPressed; at = m.position.ReadValue(); _in.mouse = m.delta.ReadValue() * 0.09f;
#else
            _in.walk = new Vector2((Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f), (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            _in.space = Input.GetKey(KeyCode.Space); _in.reel = Input.GetKey(KeyCode.LeftShift); _in.punch = Input.GetKey(KeyCode.E); _in.yank = Input.GetKey(KeyCode.Q); _in.leave = Input.GetKey(KeyCode.F); _in.dive = Input.GetKey(KeyCode.C); _in.glide = Input.GetKey(KeyCode.G); _in.flow = Input.GetKey(KeyCode.T); _in.spin = new Vector2((Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f), (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f)); _in.slow = Input.GetKey(KeyCode.R); _in.grab = Input.GetKey(KeyCode.X); _in.crouch = Input.GetKey(KeyCode.LeftControl); _in.view = Input.GetKey(KeyCode.V); _in.sweep = Input.GetKey(KeyCode.Z); _in.clash = Input.GetKey(KeyCode.B); _in.tool = Input.GetKey(KeyCode.Alpha1) ? 1 : Input.GetKey(KeyCode.Alpha2) ? 2 : Input.GetKey(KeyCode.Alpha3) ? 3 : Input.GetKey(KeyCode.Alpha4) ? 4 : 0;
            esc = Input.GetKey(KeyCode.Escape); _in.menu = Input.GetKey(KeyCode.M) || Input.GetKey(KeyCode.Tab) || esc;
            press = Input.GetMouseButton(0); other = Input.GetMouseButton(1); at = Input.mousePosition; _in.mouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 1.8f;
#endif
            // Click into the window to take the mouse. The first click only does that.
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (free && locked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (!free && !locked && ((press && !was) || _wasFree)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; _swallow = true; }
            if (!press) _swallow = false;
            _wasFree = free;
            _held = press;
            if (!locked) _in.mouse = Vector2.zero;
            _in.left = press && locked && !_swallow; _in.right = other && locked; _in.click = press && free;
            Ray r = _cam.ScreenPointToRay(at); _in.rayFrom = r.origin; _in.rayDir = r.direction;
        }
        bool _swallow, _wasFree;
    }
}
