// StudentWork: roles for a group of three.
//   P1  speed: thumbs up / down (ThumbsGesture).
//   P2  trunk: follows P2's right hand height. Raising the left hand switches to the hippo (IsHippo).
//   P3  steering: lean sideways.
// No other body-part controls are active, so calibration only needs those inputs visible.
// The group-size buttons reapply DigiPhant's default roles, so while the group is three this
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
        [Tooltip("How far above neutral (in torso lengths) P2's left hand must rise to switch to the hippo. About 1 is shoulder height with arms at the sides.")]
        [Range(.3f, 2)] public float hippoRaise = 1;
        [Tooltip("The hand must drop back below this fraction of Hippo Raise to switch back to the elephant.")]
        [Range(.2f, .9f)] public float hippoRelease = .6f;
        public bool showStatus = true;

        public bool IsHippo { get; private set; }
        public event Action<bool> HippoChanged;

        // Attach automatically to every DigiPhant controller.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            foreach (var controller in FindObjectsByType<DigiPhantController>(FindObjectsInactive.Include))
                if (controller.GetComponent<ThreePersonRoles>() == null) controller.gameObject.AddComponent<ThreePersonRoles>();
        }

        DigiPhantController controller;
        DigiPhantLocomotion locomotion;
        BoneControl[] sceneControls, roleControls;
        BoneControl trunk;
        MovementDriver sceneForward, sceneSteering, roleForward, roleSteering;
        bool applied;

        void Awake()
        {
            controller = GetComponent<DigiPhantController>();
            locomotion = GetComponent<DigiPhantLocomotion>();
            sceneControls = controller.controls;
            var sceneTrunk = Array.Find(sceneControls, c => c.label == "Trunk curl");
            if (sceneTrunk != null)
            {
                trunk = Copy(sceneTrunk);
                trunk.label = "Trunk (P2 right hand)";
                roleControls = new[] { trunk };
            }
            else roleControls = Array.Empty<BoneControl>();
            if (locomotion != null)
            {
                sceneForward = locomotion.forward;
                sceneSteering = locomotion.steering;
                roleForward = Driver(sceneForward, 1, Movement.ThumbsGesture, 1);
                // Keep the scene's steering sign so leaning turns the same way as before.
                float lean = sceneSteering.sources.Length > 0 ? Mathf.Sign(sceneSteering.sources[0].weight) : -1;
                roleSteering = Driver(sceneSteering, 3, Movement.Lean, lean == 0 ? -1 : lean);
            }
        }

        void Update()
        {
            if (controller.performerCount == 3) Apply();
            else if (applied) Restore();
            UpdateHippo();
        }

        void Apply()
        {
            if (controller.controls != roleControls)
            {
                controller.controls = roleControls;
                controller.CaptureRestPose();
            }
            if (trunk != null) { trunk.performer = 2; trunk.movement = Movement.RightHandHeight; }
            if (locomotion != null) { locomotion.forward = roleForward; locomotion.steering = roleSteering; }
            applied = true;
        }

        void Restore()
        {
            controller.ResetControls(); // Puts the trunk back at rest before its control is swapped out.
            controller.controls = sceneControls;
            if (locomotion != null) { locomotion.forward = sceneForward; locomotion.steering = sceneSteering; }
            controller.CaptureRestPose();
            controller.SetPerformerCount(controller.performerCount); // Default roles for the new size.
            applied = false;
        }

        void UpdateHippo()
        {
            bool hippo = IsHippo;
            if (!applied || controller.inputMode != InputMode.Camera) hippo = false;
            else if (controller.TryReadMovement(2, Movement.LeftHandHeight, Time.realtimeSinceStartup, out float raise))
                hippo = IsHippo ? raise > hippoRaise * hippoRelease : raise > hippoRaise;
            // While P2's left hand isn't visible, keep the current animal rather than flicker.
            if (hippo == IsHippo) return;
            IsHippo = hippo;
            HippoChanged?.Invoke(hippo);
        }

        void OnGUI()
        {
            if (!showStatus || !applied) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width - 170, 10, 160, 30), IsHippo ? "Hippo" : "Elephant", style);
        }

        static MovementDriver Driver(MovementDriver template, int performer, Movement movement, float weight) =>
            new MovementDriver
            {
                combination = template.combination,
                sensitivity = template.sensitivity,
                deadZone = template.deadZone,
                sources = new[] { new MovementSource { performer = performer, movement = movement, weight = weight } },
            };

        static BoneControl Copy(BoneControl c) => new BoneControl
        {
            label = c.label, performer = c.performer, movement = c.movement, bones = c.bones,
            localAxis = c.localAxis, degrees = c.degrees, sensitivity = c.sensitivity,
            smoothing = c.smoothing, locomotionWeight = c.locomotionWeight,
        };
    }
}
