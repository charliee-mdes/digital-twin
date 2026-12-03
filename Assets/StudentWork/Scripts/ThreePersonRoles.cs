// StudentWork: roles for a group of two or three. They drive whichever animal is out, elephant or hippo.
//   Two people:
//     P1  speed: one thumbs up walks, two thumbs up runs (thumbs down backs up).
//     P2  steering: move the head side to side.
//   Three people: P1 and P2 as above, and
//     P3  ears: flapping the arms (spreading and closing them) flaps both of the elephant's ears.
//         The hippo has no ear bones, so P3 has nothing to move while the hippo is out.
// No other body-part controls are active, so calibration only needs those inputs visible.
// The group-size buttons reapply DigiPhant's default roles, so while the group is two or three this
// re-applies its own roles every frame. For any other group size the scene's own controls come back.
using System;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantController))]
    [DefaultExecutionOrder(-50)] // Before DigiPhantController reads its controls.
    public class ThreePersonRoles : MonoBehaviour
    {
        [Tooltip("How strongly P2's head movement turns the animal. HeadShift is in shoulder widths: about 0.3 is a clear head shift.")]
        [Range(.5f, 6)] public float headSteeringSensitivity = 3;
        [Tooltip("Flip if moving the head left turns the animal right.")]
        public bool invertHeadSteering;
        [Tooltip("How strongly P3's arm flaps move the ears.")]
        [Range(.25f, 3)] public float earSensitivity = 1;

        // Attach automatically to every DigiPhant controller.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            foreach (var controller in FindObjectsByType<DigiPhantController>(FindObjectsInactive.Include))
                if (controller.GetComponent<ThreePersonRoles>() == null) controller.gameObject.AddComponent<ThreePersonRoles>();
        }

        DigiPhantController controller;
        DigiPhantLocomotion locomotion;
        BoneControl[] sceneControls, twoControls, threeControls;
        BoneControl leftEar, rightEar;
        MovementDriver sceneForward, sceneSteering, roleForward, roleSteering;
        float leanSign = -1;
        bool applied;

        void Awake()
        {
            controller = GetComponent<DigiPhantController>();
            locomotion = GetComponent<DigiPhantLocomotion>();
            sceneControls = controller.controls;
            leftEar = Role("Left ear", "Left ear (P3 arm flaps)");
            rightEar = Role("Right ear", "Right ear (P3 arm flaps)");
            twoControls = new BoneControl[0];
            threeControls = Present(leftEar, rightEar);
            if (locomotion != null)
            {
                sceneForward = locomotion.forward;
                sceneSteering = locomotion.steering;
                // One thumbs up is 0.5 and two are 1; at sensitivity 1 those land either side of the run threshold.
                roleForward = Driver(sceneForward, 1, Movement.ThumbsGesture, 1);
                roleForward.sensitivity = 1;
                // HeadShift points the same way as Lean, so keep the scene's lean sign: the head turns the animal
                // the way leaning did.
                float lean = sceneSteering.sources.Length > 0 ? Mathf.Sign(sceneSteering.sources[0].weight) : -1;
                leanSign = lean == 0 ? -1 : lean;
                roleSteering = Driver(sceneSteering, 2, Movement.HeadShift, leanSign);
            }
        }

        void Update()
        {
            int count = controller.performerCount;
            if (count == 2 || count == 3) Apply(count);
            else if (applied) Restore();
        }

        void Apply(int count)
        {
            var controls = count == 3 ? threeControls : twoControls;
            if (controller.controls != controls)
            {
                controller.ResetControls(); // Back to rest before the rest pose is captured again.
                controller.controls = controls;
                controller.CaptureRestPose();
            }
            foreach (var ear in new[] { leftEar, rightEar })
                if (ear != null)
                {
                    ear.performer = 3;
                    ear.movement = Movement.ArmSpread;
                    ear.absolute = false; // From the calibrated neutral pose (arms relaxed).
                    ear.sensitivity = earSensitivity;
                }
            if (locomotion != null)
            {
                locomotion.forward = roleForward;
                locomotion.steering = roleSteering;
                var head = roleSteering.sources[0];
                head.performer = 2;
                head.weight = invertHeadSteering ? -leanSign : leanSign;
                roleSteering.sensitivity = headSteeringSensitivity;
            }
            applied = true;
        }

        void Restore()
        {
            controller.ResetControls(); // Puts role bones back at rest before their controls are swapped out.
            controller.controls = sceneControls;
            if (locomotion != null) { locomotion.forward = sceneForward; locomotion.steering = sceneSteering; }
            controller.CaptureRestPose();
            controller.SetPerformerCount(controller.performerCount); // Default roles for the new size.
            applied = false;
        }

        // A copy of the scene's control, so the scene's own setup is untouched.
        BoneControl Role(string sceneLabel, string label)
        {
            var c = Array.Find(sceneControls, x => x.label == sceneLabel);
            if (c == null) return null;
            return new BoneControl
            {
                label = label, performer = c.performer, movement = c.movement, bones = c.bones,
                localAxis = c.localAxis, degrees = c.degrees, sensitivity = c.sensitivity,
                smoothing = c.smoothing, locomotionWeight = c.locomotionWeight,
            };
        }

        static BoneControl[] Present(params BoneControl[] controls) => Array.FindAll(controls, c => c != null);

        static MovementDriver Driver(MovementDriver template, int performer, Movement movement, float weight) =>
            new MovementDriver
            {
                combination = template.combination,
                sensitivity = template.sensitivity,
                deadZone = template.deadZone,
                sources = new[] { new MovementSource { performer = performer, movement = movement, weight = weight } },
            };
    }
}
