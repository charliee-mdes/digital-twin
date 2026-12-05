using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DigiPhant
{
    public enum SignalCombination { Sum, Average }
    [Serializable] public class MovementSource
    {
        [Range(1, 4)] public int performer = 1;
        public Movement movement;
        [Range(-2, 2)] public float weight = 1;
    }
    [Serializable] public class MovementDriver
    {
        public SignalCombination combination = SignalCombination.Average;
        public MovementSource[] sources = Array.Empty<MovementSource>();
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, .5f)] public float deadZone = .12f;
        public bool TryRead(DigiPhantController controller, float now, out float value)
        {
            value = 0;
            float totalWeight = 0;
            foreach (var source in sources)
            {
                if (source == null || Mathf.Abs(source.weight) < .0001f) continue;
                if (!controller.TryReadMovement(source.performer, source.movement, now, out float input)) return false;
                value += input * source.weight;
                totalWeight += Mathf.Abs(source.weight);
            }
            if (totalWeight == 0) return true; // An empty mapping leaves this channel at zero.
            if (combination == SignalCombination.Average) value /= totalWeight;
            value = Mathf.Clamp(value * sensitivity, -1, 1);
            value = Mathf.Abs(value) <= deadZone ? 0 : Mathf.Sign(value) * Mathf.InverseLerp(deadZone, 1, Mathf.Abs(value));
            return true;
        }
    }

    public class DigiPhantLocomotion : MonoBehaviour
    {
        public bool enableLocomotion = true;
        public Transform travelRoot;
        public Animator elephantAnimator;
        public Transform animationMotionRoot;
        public Camera followCamera;
        public bool followElephant = true;
        // StudentWork adaptation: FixedOffset is the original reference behaviour (camera slides, never turns).
        public enum CameraFollowMode { FixedOffset, Chase }
        [Tooltip("FixedOffset: original fixed-angle follow. Chase: camera sits behind the elephant and turns to look where it faces.")]
        public CameraFollowMode cameraFollowMode = CameraFollowMode.FixedOffset;
        [Min(0)] public float chaseDistance = 10;
        [Min(0)] public float chaseHeight = 5;
        [Tooltip("Point ahead of the elephant the chase camera looks at.")]
        [Min(0)] public float chaseLookAhead = 4;
        public float chaseLookHeight = 1.5f;
        [Tooltip("How quickly the chase camera catches up; zero snaps instantly.")]
        [Range(0, 20)] public float chaseSmoothing = 5;
        public AnimationClip idle, walk, run, backward, turnLeft, turnRight, walkLeft, walkRight, runLeft, runRight;
        // StudentWork adaptation: lets one walk clip stand in for run, turn and backward (the hippo has only a walk).
        [Tooltip("Playback-rate multiplier for the walk and backward slots (1 = elephant default).")]
        [Min(.05f)] public float walkClipRate = 1;
        [Tooltip("Playback-rate multiplier for the run slots (1 = elephant default).")]
        [Min(.05f)] public float runClipRate = 1;
        [Tooltip("Playback-rate multiplier for the turn-in-place slots.")]
        [Min(.05f)] public float turnClipRate = 1;
        [Tooltip("Play the backward slot's clip in reverse (use the walk clip as backward).")]
        public bool reverseBackwardClip;
        /// StudentWork adaptation: optional (from, to) => allowed destination, applied after the stage radius (e.g. course walls).
        public Func<Vector3, Vector3, Vector3> constrainTravel;
        public MovementDriver forward = new MovementDriver { sources = new[] { new MovementSource { movement = Movement.LeftHandHeight } } };
        public MovementDriver steering = new MovementDriver { sources = new[] { new MovementSource { movement = Movement.Lean } } };
        [Min(.01f)] public float walkSpeed = 1.8f;
        [Min(.01f)] public float runSpeed = 4.5f;
        [Min(.01f)] public float backwardSpeed = 1.2f;
        [Min(0)] public float turnDegreesPerSecond = 60;
        [Range(.2f, .95f)] public float runThreshold = .65f;
        [Min(.01f)] public float animationBlendSeconds = .25f;
        [Range(0, 20)] public float inputSmoothing = 6;
        [Tooltip("Maximum travel distance from the starting point, in Unity units. Zero disables the limit.")]
        [Min(0)] public float stageRadius = 15;
        [Range(-1, 1)] public float testForward;
        [Range(-1, 1)] public float testSteering;
        public string CurrentAction { get; private set; } = "Idle";
        public float CurrentSpeed { get; private set; }
        public bool AnimationActive => graph.IsValid();
        // StudentWork adaptation: one-shot actions (e.g. drinking) that pause travel and replace the gait until they finish.
        public bool ActionPlaying => actionClip != null;
        DigiPhantController controller;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] playables;
        AnimationClip[] clips;
        readonly string[] actions = { "Idle", "Walk", "Run", "Backward", "Turn left", "Turn right", "Walk left", "Walk right", "Run left", "Run right" };
        readonly Dictionary<Transform, Pose> restPose = new Dictionary<Transform, Pose>();
        Vector3 startPosition, cameraOffset, cameraStart, motionPosition;
        Quaternion startRotation, motionRotation, cameraStartRotation;
        bool initialised;
        bool previousAnimatorEnabled, previousRootMotion;
        AnimatorCullingMode previousCulling;
        RuntimeAnimatorController previousController;
        float throttle, turn, cycle;
        AnimationClipPlayable actionPlayable;
        AnimationClip actionClip;
        string actionName;
        float actionTime, actionDuration;

        void OnEnable() { controller = GetComponent<DigiPhantController>(); }
        public bool Initialise()
        {
            if (initialised) return true;
            if (!travelRoot || !elephantAnimator || !animationMotionRoot || !idle || !walk || !run || !backward || !turnLeft || !turnRight)
            { CurrentAction = "Locomotion setup incomplete"; return false; }
            controller = GetComponent<DigiPhantController>();
            startPosition = travelRoot.position;
            startRotation = travelRoot.rotation;
            if (followCamera)
            {
                cameraStart = followCamera.transform.position;
                cameraStartRotation = followCamera.transform.rotation;
                cameraOffset = cameraStart - startPosition;
                if (followElephant && cameraFollowMode == CameraFollowMode.Chase) UpdateChaseCamera(0);
            }
            motionPosition = animationMotionRoot.localPosition;
            motionRotation = animationMotionRoot.localRotation;
            foreach (var bone in elephantAnimator.GetComponentsInChildren<Transform>())
                restPose[bone] = new Pose(bone.localPosition, bone.localRotation);
            initialised = true;
            return true;
        }
        bool StartAnimation()
        {
            if (graph.IsValid()) return true;
            if (!Initialise()) return false;
            previousAnimatorEnabled = elephantAnimator.enabled;
            previousRootMotion = elephantAnimator.applyRootMotion;
            previousCulling = elephantAnimator.cullingMode;
            previousController = elephantAnimator.runtimeAnimatorController;
            elephantAnimator.runtimeAnimatorController = null;
            elephantAnimator.applyRootMotion = false;
            elephantAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            elephantAnimator.enabled = true;
            graph = PlayableGraph.Create("DigiPhant locomotion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            clips = new[] { idle, walk, run, backward, turnLeft, turnRight, walkLeft ? walkLeft : walk,
                walkRight ? walkRight : walk, runLeft ? runLeft : run, runRight ? runRight : run };
            mixer = AnimationMixerPlayable.Create(graph, clips.Length + 1); // Last input: one-shot action slot.
            playables = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
                playables[i].SetApplyFootIK(false);
                graph.Connect(playables[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1 : 0);
            }
            var output = AnimationPlayableOutput.Create(graph, "Elephant gait", elephantAnimator);
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
        public bool InputsVisible(float now)
        {
            if (!enableLocomotion) return true;
            if (controller == null) controller = GetComponent<DigiPhantController>();
            foreach (var driver in new[] { forward, steering })
                foreach (var source in driver.sources)
                    if (source != null && Mathf.Abs(source.weight) > .0001f &&
                        !controller.IsMovementVisible(source.performer, source.movement, now)) return false;
            return true;
        }
        public void ClampPerformers(int count)
        {
            foreach (var driver in new[] { forward, steering })
                foreach (var source in driver.sources)
                    if (source != null) source.performer = Mathf.Clamp(source.performer, 1, count);
            StopMotion();
        }
        public void StopMotion()
        {
            testForward = testSteering = throttle = turn = CurrentSpeed = 0;
            CurrentAction = "Idle";
            actionClip = null;
        }
        // Plays a clip in place, `repeats` times, then blends back to the gait. Returns false if animation is not running.
        public bool PlayAction(AnimationClip clip, string name, int repeats = 1)
        {
            if (clip == null || !graph.IsValid() || ActionPlaying) return false;
            int slot = clips.Length;
            if (actionPlayable.IsValid()) { graph.Disconnect(mixer, slot); actionPlayable.Destroy(); }
            actionPlayable = AnimationClipPlayable.Create(graph, clip);
            actionPlayable.SetApplyFootIK(false);
            graph.Connect(actionPlayable, 0, mixer, slot);
            mixer.SetInputWeight(slot, 0);
            actionClip = clip;
            actionName = name;
            actionTime = 0;
            actionDuration = clip.length * Mathf.Max(1, repeats);
            throttle = turn = CurrentSpeed = 0;
            return true;
        }
        public bool Evaluate(float now, float dt)
        {
            if (!enableLocomotion) { StopAnimation(); return false; }
            if (!StartAnimation()) return false;
            dt = Mathf.Clamp(dt, 0, .1f);
            float desiredForward = testForward, desiredTurn = testSteering;
            bool valid = true;
            if (controller.inputMode == InputMode.Camera)
            {
                bool moving = forward.TryRead(controller, now, out desiredForward);
                bool turning = steering.TryRead(controller, now, out desiredTurn);
                valid = moving && turning;
            }
            if (ActionPlaying)
            {
                actionTime += dt;
                if (actionTime >= actionDuration) actionClip = null;
            }
            if (!valid || ActionPlaying) { throttle = turn = 0; }
            else
            {
                float blend = inputSmoothing <= 0 ? 1 : 1 - Mathf.Exp(-inputSmoothing * dt);
                throttle = Mathf.Lerp(throttle, Mathf.Clamp(desiredForward, -1, 1), blend);
                turn = Mathf.Lerp(turn, Mathf.Clamp(desiredTurn, -1, 1), blend);
            }
            if (Mathf.Abs(throttle) < .015f) throttle = 0;
            if (Mathf.Abs(turn) < .015f) turn = 0;
            bool running = throttle > runThreshold;
            CurrentSpeed = throttle < 0 ? throttle * backwardSpeed : throttle <= runThreshold
                ? throttle / runThreshold * walkSpeed : Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(runThreshold, 1, throttle));
            int action = throttle < 0 ? 3 : throttle > 0 ? (running ? 2 : 1) : turn < 0 ? 4 : turn > 0 ? 5 : 0;
            if (throttle > 0 && Mathf.Abs(turn) > .15f) action = running ? (turn < 0 ? 8 : 9) : (turn < 0 ? 6 : 7);
            CurrentAction = ActionPlaying ? actionName : actions[action];
            float animationRate = action == 0 ? 1 : throttle != 0
                ? Mathf.Max(.15f, Mathf.Abs(CurrentSpeed) / (throttle < 0 ? backwardSpeed : running ? runSpeed : walkSpeed))
                : Mathf.Max(.15f, Mathf.Abs(turn) * turnDegreesPerSecond / 18.75f);
            float slotRate = action == 2 || action >= 8 ? runClipRate : action == 4 || action == 5 ? turnClipRate : action == 0 ? 1 : walkClipRate;
            cycle += dt * animationRate * slotRate / Mathf.Max(.01f, clips[action].length);
            cycle = Mathf.Repeat(cycle, 1);
            float weightBlend = 1 - Mathf.Exp(-dt / Mathf.Max(.01f, animationBlendSeconds));
            for (int i = 0; i < clips.Length; i++)
            {
                mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), !ActionPlaying && i == action ? 1 : 0, weightBlend));
                playables[i].SetTime((reverseBackwardClip && i == 3 ? 1 - cycle : cycle) * clips[i].length);
            }
            if (actionPlayable.IsValid())
            {
                int slot = clips.Length;
                mixer.SetInputWeight(slot, Mathf.Lerp(mixer.GetInputWeight(slot), ActionPlaying ? 1 : 0, weightBlend));
                if (ActionPlaying) actionPlayable.SetTime(Mathf.Repeat(actionTime, actionPlayable.GetAnimationClip().length));
            }
            graph.Evaluate(0);
            // The travel parent alone owns world movement. Remove exported motion-node drift.
            animationMotionRoot.localPosition = motionPosition;
            animationMotionRoot.localRotation = motionRotation;
            travelRoot.Rotate(Vector3.up, turn * turnDegreesPerSecond * dt, Space.World);
            Vector3 destination = travelRoot.position + travelRoot.forward * CurrentSpeed * dt;
            if (stageRadius > 0)
            {
                Vector3 offset = destination - startPosition;
                offset.y = 0;
                if (offset.magnitude > stageRadius)
                {
                    destination = startPosition + Vector3.ClampMagnitude(offset, stageRadius);
                    CurrentAction += " · stage edge";
                }
            }
            if (constrainTravel != null) destination = constrainTravel(travelRoot.position, destination);
            destination.y = startPosition.y;
            travelRoot.position = destination;
            if (followElephant && followCamera)
            {
                if (cameraFollowMode == CameraFollowMode.Chase) UpdateChaseCamera(dt);
                else followCamera.transform.position = destination + cameraOffset;
            }
            return true;
        }
        // Third-person camera behind the travel root, looking along its heading. dt <= 0 snaps.
        void UpdateChaseCamera(float dt)
        {
            if (!followCamera || !travelRoot) return;
            Vector3 heading = Vector3.ProjectOnPlane(travelRoot.forward, Vector3.up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.forward;
            heading.Normalize();
            Vector3 position = travelRoot.position - heading * chaseDistance + Vector3.up * chaseHeight;
            Vector3 target = travelRoot.position + heading * chaseLookAhead + Vector3.up * chaseLookHeight;
            Quaternion rotation = Quaternion.LookRotation(target - position, Vector3.up);
            var cam = followCamera.transform;
            if (dt > 0 && chaseSmoothing > 0)
            {
                float blend = 1 - Mathf.Exp(-chaseSmoothing * dt);
                position = Vector3.Lerp(cam.position, position, blend);
                rotation = Quaternion.Slerp(cam.rotation, rotation, blend);
            }
            cam.SetPositionAndRotation(position, rotation);
        }
        void RestoreCamera()
        {
            if (followCamera) followCamera.transform.SetPositionAndRotation(cameraStart, cameraStartRotation);
        }
        // StudentWork adaptation: recalibrate = false keeps the performers' neutral pose (used by game restarts).
        public void ResetPosition(bool recalibrate = true)
        {
            if (!Initialise()) return;
            StopMotion();
            travelRoot.SetPositionAndRotation(startPosition, startRotation);
            if (followElephant && cameraFollowMode == CameraFollowMode.Chase) UpdateChaseCamera(0);
            else RestoreCamera();
            if (recalibrate) controller.InvalidateCalibration();
        }
        // StudentWork adaptation: swaps the animated body (e.g. elephant -> hippo) in place. Travel root, start pose
        // and camera are kept; the gait graph is rebuilt on the next Evaluate. The new body must be active.
        public void SetBody(Animator animator, Transform motionRoot)
        {
            StopAnimation(); // Puts the old body back in its rest pose and releases its Animator.
            restPose.Clear();
            elephantAnimator = animator;
            animationMotionRoot = motionRoot;
            if (!initialised || !animator || !motionRoot) return; // Initialise captures these when it runs.
            motionPosition = motionRoot.localPosition;
            motionRotation = motionRoot.localRotation;
            foreach (var bone in animator.GetComponentsInChildren<Transform>())
                restPose[bone] = new Pose(bone.localPosition, bone.localRotation);
        }
        public void StopAnimation()
        {
            if (!graph.IsValid()) return;
            graph.Destroy();
            if (elephantAnimator)
            {
                elephantAnimator.runtimeAnimatorController = previousController;
                elephantAnimator.applyRootMotion = previousRootMotion;
                elephantAnimator.cullingMode = previousCulling;
                elephantAnimator.enabled = previousAnimatorEnabled;
            }
            foreach (var pair in restPose)
                if (pair.Key) { pair.Key.localPosition = pair.Value.position; pair.Key.localRotation = pair.Value.rotation; }
            StopMotion();
        }
        void OnDisable()
        {
            StopAnimation();
            if (initialised)
            {
                if (travelRoot) travelRoot.SetPositionAndRotation(startPosition, startRotation);
                RestoreCamera();
            }
            initialised = false;
            restPose.Clear();
        }
        string DescribeInput(MovementDriver driver)
        {
            float now = Time.realtimeSinceStartup;
            var parts = new List<string>();
            foreach (var source in driver.sources)
            {
                if (source == null || Mathf.Abs(source.weight) < .0001f) continue;
                string name = source.movement + " P" + source.performer + " = ";
                if (!controller.IsMovementVisible(source.performer, source.movement, now)) parts.Add(name + "not visible");
                else if (!controller.IsCalibrated) parts.Add(name + "not calibrated");
                else { controller.TryReadMovement(source.performer, source.movement, now, out float v); parts.Add(name + v.ToString("0.00")); }
            }
            return parts.Count == 0 ? "none mapped" : string.Join(", ", parts);
        }
        // StudentWork adaptation: the panel is split into live controls (DrawLive) and setup (DrawSettings).
        public void DrawLive(float width, GUIStyle big)
        {
            if (!enableLocomotion) { GUILayout.Label("Locomotion off (Settings)", big, GUILayout.Width(width)); return; }
            GUILayout.Label(CurrentAction + " · " + Mathf.Abs(CurrentSpeed).ToString("0.0") + " units/s", big, GUILayout.Width(width));
            var label = new GUIStyle(GUI.skin.label) { wordWrap = true };
            if (controller.inputMode == InputMode.TestSliders)
            {
                GUILayout.Label("Travel: backward / stop / forward", label, GUILayout.Width(width));
                testForward = GUILayout.HorizontalSlider(testForward, -1, 1);
                GUILayout.Label("Turn: left / straight / right", label, GUILayout.Width(width));
                testSteering = GUILayout.HorizontalSlider(testSteering, -1, 1);
            }
            GUILayout.BeginHorizontal();
            if (controller.inputMode == InputMode.TestSliders && GUILayout.Button("Stop moving")) StopMotion();
            if (GUILayout.Button("Return to starting position")) ResetPosition();
            GUILayout.EndHorizontal();
        }
        public void DrawSettings(float width)
        {
            var label = new GUIStyle(GUI.skin.label) { wordWrap = true };
            bool selected = GUILayout.Toggle(enableLocomotion, "Enable locomotion");
            if (selected != enableLocomotion) { enableLocomotion = selected; StopMotion(); }
            if (!enableLocomotion || controller.inputMode != InputMode.Camera) return;
            GUILayout.Label("Speed and steering use the movement mappings in the Inspector.", label, GUILayout.Width(width));
            GUILayout.Label("Speed input: " + DescribeInput(forward) + "\nSteering input: " + DescribeInput(steering), label, GUILayout.Width(width));
        }
    }
}
