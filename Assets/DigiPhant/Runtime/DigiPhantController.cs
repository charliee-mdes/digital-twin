using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace DigiPhant
{
    // StudentWork adaptation: ThumbsGesture comes from Tracking/bridge.py's gesture recognizer
    // (0.5 one thumbs up, 1 two thumbs up, -1 thumbs down, 0 otherwise). It is not neutral-calibrated.
    // HeadShift, also from Tracking/bridge.py, is the nose's sideways offset from the shoulders (calibrated like Lean).
    public enum Movement { LeftHandHeight, RightHandHeight, LeftFootLift, RightFootLift, Lean, ArmSpread, ThumbsGesture, HeadShift }
    public enum InputMode { TestSliders, Camera }
    // StudentWork adaptation: LeftColumn is the original reference layout.
    public enum PanelLayout { LeftColumn, Bottom }

    [Serializable] public class PerformerFrame
    {
        public int slot;
        public float[] values;
        public float[] confidence;
    }
    [Serializable] public class PoseFrame
    {
        public int version;
        public int performerCount;
        public bool upperBodyOnly;
        public PerformerFrame[] people;
    }
    [Serializable] public class BoneControl
    {
        public string label;
        [Range(1, 4)] public int performer = 1;
        public Movement movement;
        public Transform[] bones;
        [Tooltip("Rotation axis in each bone's local coordinates.")]
        public Vector3 localAxis = Vector3.forward;
        [Tooltip("Maximum rotation per bone for an input of 1. Negative values invert direction.")]
        public float degrees = 20;
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, 20)] public float smoothing = 8;
        [Range(-1, 1)] public float testValue;
        [Tooltip("How much of this gesture is added over locomotion animation. Zero lets the animation own this joint.")]
        [Range(0, 1)] public float locomotionWeight = 1;
        // StudentWork adaptation: measure from a fixed level (e.g. head height) instead of the neutral pose.
        [Tooltip("Measure from Absolute Center instead of the calibrated neutral pose.")]
        public bool absolute;
        [Tooltip("With Absolute on: the input value that means rest. Above it is positive, below negative.")]
        public float absoluteCenter;
        [NonSerialized] public float current;
    }

    public class DigiPhantController : MonoBehaviour
    {
        public InputMode inputMode = InputMode.TestSliders;
        [HideInInspector] public int performerCount = 3;
        public bool upperBodyOnly;
        public BoneControl[] controls = Array.Empty<BoneControl>();
        [Tooltip("Local camera bridge port. Change outside Play mode.")]
        public int port = 5055;
        [Range(0, 1)] public float minimumConfidence = .5f;
        [Min(.1f)] public float trackingTimeout = .5f;
        public bool showControls = true;
        public bool showCameraPreview = true;
        [Tooltip("LeftColumn: original reference layout. Bottom: elephant on top; large camera preview and controls in a strip along the bottom.")]
        public PanelLayout panelLayout = PanelLayout.LeftColumn;
        [Tooltip("Bottom layout only: fraction of the Game view height used by the bottom strip.")]
        [Range(.25f, .6f)] public float bottomPanelFraction = .42f;
        public string Status { get; private set; } = "Test sliders ready";
        public int ReceivedFrames { get; private set; }
        public bool IsCalibrated { get; private set; }
        float calibrationDeadline = -1;
        public bool CalibrationPending => calibrationDeadline >= 0;
        public const int ChannelCount = 8; // Packets with fewer channels (6 or 7, from older bridges) are accepted; the missing ones are then not visible.
        readonly float[,] values = new float[4, ChannelCount];
        readonly float[,] confidence = new float[4, ChannelCount];
        readonly float[,] neutral = new float[4, ChannelCount];
        readonly float[] lastSeen = { -1000, -1000, -1000, -1000 };
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        UdpClient socket;
        Vector2 scroll, settingsScroll;
        bool showSettings;
        float nextCountRequest;
        int previousCount;
        InputMode previousMode;
        bool previousUpperBodyOnly;

        void OnEnable()
        {
            if (Application.isPlaying && !Application.isBatchMode && showCameraPreview && GetComponent<DigiPhantCameraPreview>() == null)
                gameObject.AddComponent<DigiPhantCameraPreview>();
            if (Application.isPlaying && !Application.isBatchMode && GetComponent<DigiPhantRecording>() == null)
                gameObject.AddComponent<DigiPhantRecording>();
            previousCount = performerCount;
            previousUpperBodyOnly = upperBodyOnly;
            ClearTracking();
            nextCountRequest = 0;
            ReceivedFrames = 0;
            Status = "Test sliders ready";
            CaptureRestPose();
            previousMode = inputMode;
            if (inputMode == InputMode.Camera) StartReceiver();
        }
        public void SetPerformerCount(int count)
        {
            performerCount = previousCount = Mathf.Clamp(count, 1, 4);
            foreach (var c in controls)
            {
                switch (c.label)
                {
                    case "Front left leg": case "Front right leg": c.performer = 1; break;
                    case "Rear left leg": case "Rear right leg": case "Tail sway":
                        c.performer = Mathf.Min(2, performerCount); break;
                    case "Head turn": case "Left ear": case "Right ear":
                        c.performer = Mathf.Min(3, performerCount); break;
                    case "Trunk curl": c.performer = performerCount; break;
                    default: c.performer = Mathf.Clamp(c.performer, 1, performerCount); break;
                }
            }
            GetComponent<DigiPhantLocomotion>()?.ClampPerformers(performerCount);
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Group size changed. Set neutral pose again in Camera mode.";
        }
        public void SetUpperBodyOnly(bool enabled)
        {
            upperBodyOnly = previousUpperBodyOnly = enabled;
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Movement mode changed. Wait for camera, then set neutral pose.";
        }
        public void CaptureRestPose()
        {
            rest.Clear();
            foreach (var c in controls)
                if (c.bones != null)
                    foreach (var bone in c.bones)
                        if (bone != null && !rest.ContainsKey(bone)) rest.Add(bone, bone.localRotation);
        }
        void StartReceiver()
        {
            StopReceiver();
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                socket.Client.Blocking = false;
                Status = "Waiting for local camera bridge";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { StopReceiver(); Status = "Cannot open camera port: " + e.Message; }
        }
        void StopReceiver() { socket?.Close(); socket = null; }
        public void SetInputMode(InputMode mode)
        {
            inputMode = previousMode = mode;
            ClearTracking();
            if (mode == InputMode.Camera) StartReceiver();
            else { StopReceiver(); Status = "Test sliders ready"; }
        }
        void ClearTracking()
        {
            calibrationDeadline = -1;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
            IsCalibrated = false;
            Array.Clear(confidence, 0, confidence.Length);
            Array.Clear(neutral, 0, neutral.Length);
            for (int i = 0; i < 4; i++) lastSeen[i] = -1000;
        }
        public bool AcceptPacket(string json, float now)
        {
            PoseFrame frame;
            try { frame = JsonUtility.FromJson<PoseFrame>(json); }
            catch (ArgumentException) { return false; }
            if (frame == null || frame.version != 1 || frame.people == null || frame.people.Length > 4) return false;
            if (frame.performerCount != 0 && frame.performerCount != performerCount)
            {
                Array.Clear(confidence, 0, confidence.Length);
                Status = "Updating camera group size...";
                return false;
            }
            if (frame.upperBodyOnly != upperBodyOnly)
            {
                Array.Clear(confidence, 0, confidence.Length);
                Status = "Updating camera movement mode...";
                return false;
            }
            var slots = new HashSet<int>();
            foreach (var p in frame.people)
            {
                if (p == null || p.slot < 1 || p.slot > 4 || !slots.Add(p.slot) ||
                    p.values == null || p.confidence == null || p.values.Length < 6 || p.values.Length > ChannelCount ||
                    p.confidence.Length != p.values.Length) return false;
                for (int k = 0; k < p.values.Length; k++)
                    if (!Finite(p.values[k]) || !Finite(p.confidence[k]) || p.confidence[k] < 0 || p.confidence[k] > 1) return false;
            }
            Array.Clear(confidence, 0, confidence.Length);
            foreach (var p in frame.people)
            {
                int i = p.slot - 1;
                lastSeen[i] = now;
                for (int k = 0; k < p.values.Length; k++)
                { values[i, k] = Mathf.Clamp(p.values[k], -3, 3); confidence[i, k] = p.confidence[k]; }
            }
            ReceivedFrames++;
            return true;
        }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public void PollCamera(float now)
        {
            if (socket == null) return;
            try
            {
                if (now >= nextCountRequest)
                {
                    var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount + ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") + "}");
                    socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                    nextCountRequest = now + .5f;
                }
                // Bound per-frame work; use the newest datagram from this batch.
                byte[] latest = null;
                IPEndPoint sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 64 && socket.Available > 0; i++) latest = socket.Receive(ref sender);
                if (latest != null && latest.Length < 16000 && !AcceptPacket(Encoding.UTF8.GetString(latest), now))
                    Status = "Ignored invalid camera packet";
            }
            catch (SocketException e) { Status = "Camera connection: " + e.Message; }
        }
        public bool IsTracked(int slot, float now)
        {
            int i = slot - 1;
            if (i < 0 || i >= 4 || now - lastSeen[i] > trackingTimeout) return false;
            for (int k = 0; k < ChannelCount; k++) if (confidence[i, k] >= minimumConfidence) return true;
            return false;
        }
        public void ReassignPeople()
        {
            ClearTracking();
            if (socket == null) return;
            try
            {
                var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount + ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") + ",\"reset\":true}");
                socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                Status = "Reassigning people. Set neutral pose when visible.";
            }
            catch (SocketException e) { Status = e.Message; }
        }
        public void InvalidateCalibration()
        {
            calibrationDeadline = -1;
            IsCalibrated = false;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
        }
        public bool IsMovementVisible(int performer, Movement movement, float now)
        {
            int i = performer - 1, k = (int)movement;
            return i >= 0 && i < performerCount && k >= 0 && k < ChannelCount &&
                IsTracked(performer, now) && confidence[i, k] >= minimumConfidence;
        }
        public bool TryReadMovement(int performer, Movement movement, float now, out float value)
        {
            value = 0;
            if (!IsCalibrated || !IsMovementVisible(performer, movement, now)) return false;
            value = values[performer - 1, (int)movement];
            if (movement != Movement.ThumbsGesture) value -= neutral[performer - 1, (int)movement]; // Gestures are absolute.
            return true;
        }
        public void BeginCalibrationCountdown(float now)
        {
            if (inputMode != InputMode.Camera) return;
            InvalidateCalibration();
            ResetControls();
            calibrationDeadline = now + 10;
            Status = "Get into your neutral pose and hold still.";
        }
        public void CancelCalibrationCountdown()
        {
            calibrationDeadline = -1;
            Status = "Calibration cancelled. Set neutral pose when ready.";
        }
        public void UpdateCalibrationCountdown(float now)
        {
            if (!CalibrationPending || now < calibrationDeadline) return;
            calibrationDeadline = -1;
            CalibrateAt(now);
        }
        public void Calibrate() => CalibrateAt(Time.realtimeSinceStartup);
        public bool CalibrateAt(float now)
        {
            calibrationDeadline = -1;
            // Require every mapped input, so occluded landmarks cannot silently become neutral.
            foreach (var c in controls)
            {
                int i = c.performer - 1, k = (int)c.movement;
                if (i < 0 || i >= performerCount || k < 0 || k >= ChannelCount ||
                    !IsTracked(c.performer, now) || confidence[i, k] < minimumConfidence)
                {
                    // StudentWork adaptation: name the control, so it's clear which body part to bring into view.
                    Status = "Calibration needs all assigned movements visible: " + c.label + " (P" + c.performer + " " + c.movement + ") is not.";
                    return false;
                }
            }
            var locomotion = GetComponent<DigiPhantLocomotion>();
            if (locomotion != null && locomotion.isActiveAndEnabled && !locomotion.InputsVisible(now))
            { Status = "Calibration needs speed and steering inputs visible"; return false; }
            Array.Copy(values, neutral, values.Length);
            IsCalibrated = true;
            Status = "Neutral pose saved";
            return true;
        }
        public void ResetControls()
        {
            foreach (var c in controls) { c.testValue = 0; c.current = 0; }
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
        }
        public void ApplyControls(float now, float dt)
        {
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            var locomotion = GetComponent<DigiPhantLocomotion>();
            bool animated = locomotion != null && locomotion.isActiveAndEnabled && locomotion.Evaluate(now, dt);
            foreach (var c in controls)
            {
                float target = 0;
                int i = c.performer - 1, k = (int)c.movement;
                if (i >= 0 && i < performerCount && k >= 0 && k < ChannelCount)
                {
                    if (inputMode == InputMode.TestSliders) target = c.testValue;
                    else if (IsCalibrated && IsTracked(c.performer, now) && confidence[i, k] >= minimumConfidence)
                        target = c.movement == Movement.ThumbsGesture ? values[i, k] : values[i, k] - (c.absolute ? c.absoluteCenter : neutral[i, k]);
                }
                target = Mathf.Clamp(target * c.sensitivity, -1, 1);
                c.current = c.smoothing <= 0 ? target : Mathf.Lerp(c.current, target, 1 - Mathf.Exp(-c.smoothing * dt));
                if (c.bones == null || c.localAxis.sqrMagnitude < .0001f) continue;
                foreach (var bone in c.bones)
                    if (bone != null && rest.ContainsKey(bone))
                        bone.localRotation *= Quaternion.AngleAxis(c.current * c.degrees * (animated ? c.locomotionWeight : 1), c.localAxis.normalized);
            }
        }
        void LateUpdate()
        {
            if (previousUpperBodyOnly != upperBodyOnly) SetUpperBodyOnly(upperBodyOnly);
            if (previousCount != performerCount) SetPerformerCount(performerCount);
            if (previousMode != inputMode) SetInputMode(inputMode);
            if (inputMode == InputMode.Camera) PollCamera(Time.realtimeSinceStartup);
            UpdateCalibrationCountdown(Time.realtimeSinceStartup);
            ApplyControls(Time.realtimeSinceStartup, Time.deltaTime);
            var stageCamera = Camera.main;
            if (stageCamera != null)
            {
                if (showControls && panelLayout == PanelLayout.Bottom)
                {
                    // Viewport rects start at the bottom-left: leave the bottom strip for the panel.
                    float bottom = BottomPanelHeight() / Mathf.Max(1, Screen.height);
                    stageCamera.rect = new Rect(0, bottom, 1, 1 - bottom);
                }
                else
                {
                    float left = showControls ? (Mathf.Min(350, Screen.width * .32f) + 20) / Mathf.Max(1, Screen.width) : 0;
                    stageCamera.rect = new Rect(left, 0, 1 - left, 1);
                }
            }
        }
        float BottomPanelHeight() => Mathf.Round(Screen.height * Mathf.Clamp(bottomPanelFraction, .25f, .6f));
        void OnDisable() { calibrationDeadline = -1; StopReceiver(); GetComponent<DigiPhantLocomotion>()?.StopAnimation(); ResetControls(); }
        void OnGUI()
        {
            if (!showControls) return;
            float width;
            if (panelLayout == PanelLayout.Bottom)
            {
                // Bottom strip: large camera preview on the left, scrolling controls to its right.
                float stripHeight = BottomPanelHeight();
                float top = Screen.height - stripHeight;
                GUI.DrawTexture(new Rect(0, top, Screen.width, stripHeight), Texture2D.blackTexture, ScaleMode.StretchToFill, false);
                float pad = 10;
                float previewHeight = stripHeight - 2 * pad;
                float previewWidth = Mathf.Min(previewHeight * 4f / 3f, Screen.width * .55f);
                GetComponent<DigiPhantCameraPreview>()?.DrawPanel(new Rect(pad, top + pad, previewWidth, previewHeight));
                float controlsX = previewWidth + 2 * pad;
                width = Mathf.Max(200, Screen.width - controlsX - pad);
                GUILayout.BeginArea(new Rect(controlsX, top + pad, width, previewHeight), GUI.skin.box);
            }
            else
            {
                width = Mathf.Min(350, Screen.width * .32f);
                GUI.DrawTexture(new Rect(0, 0, width + 20, Screen.height), Texture2D.blackTexture, ScaleMode.StretchToFill, false);
                GUILayout.BeginArea(new Rect(10, 10, width, Screen.height - 20), GUI.skin.box);
                GetComponent<DigiPhantCameraPreview>()?.DrawInline(width - 20);
            }
            // StudentWork adaptation: live panel with large status text; setup lives in a separate Settings panel.
            int big = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .032f), 18, 40);
            var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            var statusStyle = new GUIStyle(labelStyle) { fontSize = big, fontStyle = FontStyle.Bold };
            var subStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(big * .7f) };
            var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(big * .55f) };
            float w = width - 32;
            void Label(string text) => GUILayout.Label(text, labelStyle, GUILayout.Width(w));
            float now = Time.realtimeSinceStartup;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Status, statusStyle, GUILayout.Width(w - 120));
            if (GUILayout.Button(showSettings ? "Close" : "Settings", buttonStyle, GUILayout.Width(110), GUILayout.Height(big * 1.4f)))
                showSettings = !showSettings;
            GUILayout.EndHorizontal();
            GetComponent<DigiPhantLocomotion>()?.DrawLive(w, statusStyle);
            if (inputMode == InputMode.Camera)
            {
                var people = new List<string>();
                for (int i = 1; i <= performerCount; i++) people.Add("P" + i + (IsTracked(i, now) ? " visible" : " lost"));
                GUILayout.Label(string.Join(" · ", people), subStyle, GUILayout.Width(w));
                if (CalibrationPending)
                {
                    int seconds = Mathf.Max(0, Mathf.CeilToInt(calibrationDeadline - now));
                    GUILayout.Label("Neutral pose in " + seconds + " s — hold still", statusStyle, GUILayout.Width(w));
                    if (GUILayout.Button("Cancel countdown", buttonStyle)) CancelCalibrationCountdown();
                }
                else
                {
                    if (!IsCalibrated) GUILayout.Label("Set neutral pose to begin. Keep shoulders and both hands in view.", subStyle, GUILayout.Width(w));
                    if (GUILayout.Button("Set neutral pose (10 seconds)", buttonStyle, GUILayout.Height(big * 1.4f)))
                        BeginCalibrationCountdown(now);
                }
            }
            else
            {
                Label("Move a slider to test its elephant part.");
                foreach (var c in controls)
                {
                    Label(c.label + "  · P" + c.performer);
                    c.testValue = GUILayout.HorizontalSlider(c.testValue, -1, 1);
                }
                if (GUILayout.Button("Reset body sliders")) ResetControls();
            }
            GUILayout.Space(8);
            GetComponent<DigiPhantRecording>()?.DrawControls(w, subStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (showSettings) DrawSettings(labelStyle, statusStyle, buttonStyle);
        }
        // Setup that is chosen before a session rather than during it, drawn over the elephant view.
        void DrawSettings(GUIStyle labelStyle, GUIStyle titleStyle, GUIStyle buttonStyle)
        {
            float available = panelLayout == PanelLayout.Bottom ? Screen.height - BottomPanelHeight() : Screen.height;
            float left = panelLayout == PanelLayout.Bottom || !showControls ? 0 : Mathf.Min(350, Screen.width * .32f) + 20;
            float width = Mathf.Min(560, Screen.width - left - 40);
            float height = Mathf.Max(160, Mathf.Min(640, available - 40));
            var area = new Rect(left + (Screen.width - left - width) / 2, 20, width, height);
            GUI.DrawTexture(area, Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            GUILayout.BeginArea(area, GUI.skin.box);
            float w = width - 40;
            void Label(string text) => GUILayout.Label(text, labelStyle, GUILayout.Width(w));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Settings", titleStyle, GUILayout.Width(w - 110));
            if (GUILayout.Button("Close", buttonStyle, GUILayout.Width(100))) showSettings = false;
            GUILayout.EndHorizontal();
            settingsScroll = GUILayout.BeginScrollView(settingsScroll);
            Label("DIGIPHANT | collective digital twin");
            GUILayout.Space(6);
            Label("Group size");
            int count = GUILayout.Toolbar(performerCount - 1, new[] { "1", "2", "3", "4" }) + 1;
            if (count != performerCount) SetPerformerCount(count);
            GUILayout.Space(6);
            Label("Body tracking");
            bool upper = GUILayout.Toolbar(upperBodyOnly ? 1 : 0, new[] { "Full body", "Seated / upper body" }) == 1;
            if (upper != upperBodyOnly) SetUpperBodyOnly(upper);
            if (upperBodyOnly) Label("Keep shoulders and hands visible. Raise hands for legs; tilt shoulders for steering, head and tail. Thumbs drive travel: one up walks, two up runs, thumbs down backs up.");
            GUILayout.Space(6);
            Label("Input");
            int mode = GUILayout.Toolbar((int)inputMode, new[] { "Test sliders", "Camera" });
            if (mode != (int)inputMode) SetInputMode((InputMode)mode);
            GUILayout.Space(6);
            GetComponent<DigiPhantLocomotion>()?.DrawSettings(w);
            if (inputMode == InputMode.Camera)
            {
                GUILayout.Space(6);
                Label("If performers swap or get lost, reassign them, then set the neutral pose again.");
                if (GUILayout.Button("Reassign people")) ReassignPeople();
            }
            GUILayout.Space(8);
            Label("To adapt: stop Play, select DigiPhant Controls,\nthen edit Controls in the Inspector.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
