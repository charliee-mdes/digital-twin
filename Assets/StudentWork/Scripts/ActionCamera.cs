// StudentWork: when the elephant interacts with a landmark (drinking at the basin, eating at the bush),
// the camera eases round to a side-on shot that frames both the elephant and the landmark, holds it
// for the whole animation (and any level swap HippoRiverLevel runs afterwards), then eases back to
// the normal follow view.
// DigiPhantLocomotion keeps computing its follow view every frame. This component blends its shot on
// top in LateUpdate and puts the follow pose back before the next frame, so the follow camera never
// sees the override and the return lands exactly on the default view.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantLocomotion))]
    [DefaultExecutionOrder(100)] // After DigiPhantController.LateUpdate, which moves the follow camera.
    public class ActionCamera : MonoBehaviour
    {
        [Tooltip("Degrees round from the elephant's side towards its face (0 = pure side view).")]
        [Range(0, 80)] public float angleTowardsFace = 30;
        [Tooltip("Degrees the shot looks down.")]
        [Range(0, 60)] public float elevation = 18;
        [Tooltip("Extra room around the elephant and landmark (1 = tight).")]
        [Range(1, 2.5f)] public float framing = 1.25f;
        [Min(1)] public float minimumDistance = 6;
        [Tooltip("Seconds to ease into the action shot.")]
        [Min(0)] public float blendIn = .8f;
        [Tooltip("Seconds to ease back to the follow view.")]
        [Min(0)] public float blendOut = 1.2f;

        // Attach automatically to every elephant that has landmark actions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            foreach (var action in FindObjectsByType<LandmarkAction>(FindObjectsInactive.Include))
                if (action.GetComponent<ActionCamera>() == null) action.gameObject.AddComponent<ActionCamera>();
        }

        DigiPhantLocomotion locomotion;
        readonly List<LandmarkAction> actions = new List<LandmarkAction>();
        HippoRiverLevel level;
        float weight; // 0 = follow view, 1 = action shot
        bool holding, overridden;
        Vector3 shotPosition, basePosition;
        Quaternion shotRotation, baseRotation;

        void Awake()
        {
            locomotion = GetComponent<DigiPhantLocomotion>();
            level = GetComponent<HippoRiverLevel>();
            foreach (var a in GetComponents<LandmarkAction>()) Register(a);
        }

        /// Frames a landmark action added after this camera started (e.g. the Fiona memorial, built at Play).
        public void Register(LandmarkAction action)
        {
            if (action == null || actions.Contains(action)) return;
            actions.Add(action);
            action.ActionStarted += () => OnActionStarted(action);
        }

        void OnActionStarted(LandmarkAction action)
        {
            if (!enabled || locomotion.followCamera == null || locomotion.travelRoot == null) return;
            ComputeShot(action.LandmarkBounds);
            holding = true;
        }

        bool Busy()
        {
            foreach (var a in actions) if (a.IsPlaying) return true;
            return level != null && level.IsTransitioning;
        }

        // Before anything moves the camera this frame, give the follow logic its own pose back.
        void Update()
        {
            if (!overridden) return;
            var cam = locomotion.followCamera;
            if (cam != null) cam.transform.SetPositionAndRotation(basePosition, baseRotation);
            overridden = false;
        }

        void LateUpdate()
        {
            var cam = locomotion.followCamera;
            if (cam == null) return;
            if (holding && !Busy()) holding = false;
            float target = holding ? 1 : 0;
            float seconds = holding ? blendIn : blendOut;
            weight = seconds <= 0 ? target : Mathf.MoveTowards(weight, target, Time.deltaTime / seconds);
            if (weight <= 0) return;

            var t = cam.transform;
            basePosition = t.position;
            baseRotation = t.rotation;
            float s = Mathf.SmoothStep(0, 1, weight);
            t.SetPositionAndRotation(Vector3.Lerp(basePosition, shotPosition, s), Quaternion.Slerp(baseRotation, shotRotation, s));
            overridden = true;
        }

        void OnDisable()
        {
            if (overridden && locomotion != null && locomotion.followCamera != null)
                locomotion.followCamera.transform.SetPositionAndRotation(basePosition, baseRotation);
            overridden = holding = false;
            weight = 0;
        }

        // A fixed shot from the elephant's side, turned towards its face, framing elephant + landmark.
        void ComputeShot(Bounds landmark)
        {
            Transform root = locomotion.travelRoot;
            var renderers = root.GetComponentsInChildren<Renderer>();
            Bounds subject = renderers.Length > 0 ? renderers[0].bounds : new Bounds(root.position + Vector3.up, Vector3.one * 2);
            foreach (var r in renderers) subject.Encapsulate(r.bounds);
            if (landmark.size != Vector3.zero) subject.Encapsulate(landmark);

            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            // Use the side the camera is already on, so it swings the short way round.
            Camera cam = locomotion.followCamera;
            if (Vector3.Dot(cam.transform.position - subject.center, side) < 0) side = -side;
            Vector3 flat = Vector3.RotateTowards(side, forward, angleTowardsFace * Mathf.Deg2Rad, 0);
            Vector3 direction = flat * Mathf.Cos(elevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevation * Mathf.Deg2Rad);

            float vertical = cam.fieldOfView * .5f * Mathf.Deg2Rad;
            float horizontal = Mathf.Atan(Mathf.Tan(vertical) * cam.aspect);
            float radius = subject.extents.magnitude * framing;
            float distance = Mathf.Max(minimumDistance, radius / Mathf.Sin(Mathf.Min(vertical, horizontal)));

            Vector3 focus = subject.center;
            shotPosition = focus + direction.normalized * distance;
            shotPosition.y = Mathf.Max(shotPosition.y, root.position.y + 1);
            shotRotation = Quaternion.LookRotation(focus - shotPosition, Vector3.up);
        }
    }
}
