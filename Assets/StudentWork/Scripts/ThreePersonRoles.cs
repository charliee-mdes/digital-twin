// StudentWork: roles for a group of three, or two.
//   Three people:
//     P1  speed: thumbs up / down (ThumbsGesture).
//     P2  steering: lean sideways.
//     P3  ears: raising the left hand moves the left ear, the right hand the right ear.
//   Two people:
//     P1  speed and steering.
//     P2  trunk: right hand above their head curls it up, below their head down.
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
        [Tooltip("Top of the head above the shoulders, in torso lengths (full body). P2's right hand above this curls the trunk up.")]
        [Range(0, 1.5f)] public float headHeight = .6f;
        [Tooltip("The same in Seated / upper body mode, where heights are in shoulder widths.")]
        [Range(0, 2)] public float headHeightSeated = .9f;
        [Tooltip("How strongly the trunk follows the hand's distance from head height.")]
        [Range(.5f, 3)] public float trunkSensitivity = 1.5f;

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
        BoneControl trunk, leftEar, rightEar;
        MovementDriver sceneForward, sceneSteering, roleForward, roleSteering;
        bool applied;

        void Awake()
        {
            controller = GetComponent<DigiPhantController>();
            locomotion = GetComponent<DigiPhantLocomotion>();
            sceneControls = controller.controls;
            trunk = Role("Trunk curl", "Trunk (P2 right hand)");
            leftEar = Role("Left ear", "Left ear (P3 left hand)");
            rightEar = Role("Right ear", "Right ear (P3 right hand)");
            twoControls = Present(trunk);
            threeControls = Present(leftEar, rightEar);
            if (locomotion != null)
            {
                sceneForward = locomotion.forward;
                sceneSteering = locomotion.steering;
                roleForward = Driver(sceneForward, 1, Movement.ThumbsGesture, 1);
                // Keep the scene's steering sign so leaning turns the same way as before.
                float lean = sceneSteering.sources.Length > 0 ? Mathf.Sign(sceneSteering.sources[0].weight) : -1;
                roleSteering = Driver(sceneSteering, 2, Movement.Lean, lean == 0 ? -1 : lean);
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
            if (trunk != null)
            {
                trunk.performer = 2;
                trunk.movement = Movement.RightHandHeight;
                trunk.absolute = true; // Measured from head height, not the neutral pose.
                trunk.absoluteCenter = controller.upperBodyOnly ? headHeightSeated : headHeight;
                trunk.sensitivity = trunkSensitivity;
            }
            if (leftEar != null) { leftEar.performer = 3; leftEar.movement = Movement.LeftHandHeight; }
            if (rightEar != null) { rightEar.performer = 3; rightEar.movement = Movement.RightHandHeight; }
            if (locomotion != null)
            {
                locomotion.forward = roleForward;
                locomotion.steering = roleSteering;
                roleSteering.sources[0].performer = count == 3 ? 2 : 1; // P2 steers; with two, P1 does.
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
