// StudentWork: roles for a group of two or three. They drive whichever animal is out, elephant or hippo.
//   Two people:
//     P1  speed: one thumbs up walks, two thumbs up runs (thumbs down backs up).
//     P2  steering: move the head side to side.
//   Three people: P1 and P2 as above, and
//     P3  stand up: raising either hand rears the animal up onto its hind legs (elephant and hippo); lowering it
//         brings the animal back down. Hand height is measured from the neutral pose (hands relaxed at the
//         sides); about shoulder height is a full stand. StandUp tips the body; this sets how far.
// No other body-part controls are active, so calibration only needs those inputs visible.
// The group-size buttons reapply DigiPhant's default roles, so while the group is two or three this
// re-applies its own roles every frame. For any other group size the scene's own controls come back.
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
        [Tooltip("How far P3 must raise a hand for a full stand: higher values need a smaller movement.")]
        [Range(.25f, 3)] public float standSensitivity = 1;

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
        BoneControl standLeft, standRight;
        StandUp standUp;
        MovementDriver sceneForward, sceneSteering, roleForward, roleSteering;
        float leanSign = -1;
        bool applied;

        void Awake()
        {
            controller = GetComponent<DigiPhantController>();
            locomotion = GetComponent<DigiPhantLocomotion>();
            sceneControls = controller.controls;
            // No bones: the controller only measures these; StandUp moves the body.
            standLeft = HandRaise("Stand up (P3 left hand)", Movement.LeftHandHeight);
            standRight = HandRaise("Stand up (P3 right hand)", Movement.RightHandHeight);
            twoControls = new BoneControl[0];
            threeControls = new[] { standLeft, standRight };
            if (locomotion != null)
            {
                standUp = GetComponent<StandUp>();
                if (standUp == null) standUp = gameObject.AddComponent<StandUp>();
            }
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
            foreach (var hand in threeControls)
            {
                hand.performer = 3;
                hand.absolute = false; // From the calibrated neutral pose (hands relaxed at the sides).
                hand.sensitivity = standSensitivity;
            }
            // Either hand: whichever is higher. A hand lowered below neutral doesn't push the animal down.
            if (standUp != null) standUp.lift = count == 3 ? Mathf.Max(0, standLeft.current, standRight.current) : 0;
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
            if (standUp != null) standUp.lift = 0;
            applied = false;
        }

        static BoneControl HandRaise(string label, Movement movement) => new BoneControl
        {
            label = label, performer = 3, movement = movement, bones = new Transform[0], localAxis = Vector3.zero,
            degrees = 0, sensitivity = 1, smoothing = 8, locomotionWeight = 1,
        };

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
