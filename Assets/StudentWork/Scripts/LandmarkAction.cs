// StudentWork: plays an elephant animation when the elephant walks up to a landmark and faces it.
// The Savannah course has no colliders, so the trigger tests the elephant's front against the
// landmark's renderer bounds on the ground plane. It re-arms once the elephant has walked away,
// so each visit plays the action once. Subclasses choose the landmark and the action's name.
using System;
using DigiPhant;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace StudentWork
{
    [RequireComponent(typeof(DigiPhantLocomotion))]
    public abstract class LandmarkAction : MonoBehaviour
    {
        [FormerlySerializedAs("drinkClip")] public AnimationClip clip;
        [Tooltip("Landmark root; found by name under the Savannah course when empty.")]
        [FormerlySerializedAs("basin")] public Transform landmark;
        [FormerlySerializedAs("basinName")] public string landmarkName;
        [Tooltip("How close the elephant's front must get to the landmark's edge.")]
        [Min(0)] public float triggerDistance = 1.5f;
        [Tooltip("The elephant must face the landmark within this angle.")]
        [Range(10, 180)] public float facingAngle = 70;
        [Tooltip("Extra distance the elephant must walk away before the action can play again.")]
        [Min(0)] public float rearmDistance = 2;
        [FormerlySerializedAs("drinkRepeats")] [Min(1)] public int repeats = 1;
        /// Raised when the action's animation starts.
        public event Action ActionStarted;
        /// Raised once the action's animation has finished (or been cancelled).
        public event Action ActionFinished;
        /// True from the moment the action starts until its animation ends.
        public bool IsPlaying => playing;
        /// The landmark's world bounds (valid once a landmark is set).
        public Bounds LandmarkBounds => landmarkBounds;

        protected abstract string ActionLabel { get; }
        protected abstract string DefaultLandmarkName { get; }
        string LandmarkName => string.IsNullOrEmpty(landmarkName) ? DefaultLandmarkName : landmarkName;

        void Reset() { landmarkName = DefaultLandmarkName; }

        DigiPhantLocomotion locomotion;
        Bounds landmarkBounds;
        float frontReach;
        bool ready, armed = true, playing;

        void Start()
        {
            locomotion = GetComponent<DigiPhantLocomotion>();
            if (!ready) SetLandmark(landmark != null ? landmark : FindLandmark());
        }

        /// Points the trigger at a (possibly new) landmark and re-arms it.
        public void SetLandmark(Transform target)
        {
            landmark = target;
            ready = false;
            armed = true;
            frontReach = 0; // Re-measured on the next check: the body may have changed (e.g. elephant -> hippo).
            if (landmark == null) { Debug.LogWarning(GetType().Name + ": no '" + LandmarkName + "' found in the scene."); return; }
            var renderers = landmark.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Debug.LogWarning(GetType().Name + ": the landmark has no renderers."); return; }
            landmarkBounds = renderers[0].bounds;
            foreach (var r in renderers) landmarkBounds.Encapsulate(r.bounds);
            ready = true;
        }

        /// Finds the landmark when none is assigned; subclasses outside the savannah override this.
        protected virtual Transform FindLandmark()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("Savannah Course"))
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name.EndsWith(LandmarkName)) return t;
            return null;
        }

        /// Lets the action play again on the next visit (e.g. after the elephant is moved back to the start).
        public void Rearm() { armed = true; playing = false; }

        void Update()
        {
            if (locomotion == null) return;
            if (playing && !locomotion.ActionPlaying) { playing = false; ActionFinished?.Invoke(); }
            if (!ready || clip == null || locomotion.travelRoot == null || !locomotion.AnimationActive) return;
            if (frontReach <= 0) frontReach = MeasureFrontReach();
            Transform root = locomotion.travelRoot;
            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            Vector3 front = root.position + forward * frontReach;
            float gap = FlatDistanceToLandmark(front);
            if (!armed)
            {
                if (gap > triggerDistance + rearmDistance) armed = true;
                return;
            }
            if (gap > triggerDistance || locomotion.ActionPlaying) return;
            Vector3 toLandmark = Vector3.ProjectOnPlane(landmarkBounds.center - root.position, Vector3.up);
            if (Vector3.Angle(forward, toLandmark) > facingAngle) return;
            if (locomotion.PlayAction(clip, ActionLabel, repeats)) { armed = false; playing = true; ActionStarted?.Invoke(); }
        }

        // Distance on the ground plane from a point to the landmark's footprint (zero inside it).
        float FlatDistanceToLandmark(Vector3 point)
        {
            Vector3 min = landmarkBounds.min, max = landmarkBounds.max;
            float dx = Mathf.Max(min.x - point.x, 0, point.x - max.x);
            float dz = Mathf.Max(min.z - point.z, 0, point.z - max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // Half the elephant's length along its heading, measured once from its renderers.
        float MeasureFrontReach()
        {
            Transform root = locomotion.travelRoot;
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return 1;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            Vector3 e = bounds.extents;
            float reach = Mathf.Abs(forward.x) * e.x + Mathf.Abs(forward.z) * e.z;
            return Mathf.Max(.5f, reach);
        }
    }
}
