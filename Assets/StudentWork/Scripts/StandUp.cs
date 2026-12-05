// StudentWork: rears the animal up onto its hind legs, elephant or hippo. ThreePersonRoles sets `lift` each frame
// from P3's raised hand: 0 stands on all fours, 1 is fully reared at `standDegrees`.
// The whole body (the locomotion's animation motion root) tips back about the animal's sideways axis, through a
// pivot near the hind feet, so the front of the body rises and the back feet stay on the ground. It is applied
// after the gait has posed the body and undone at the start of the next frame, so it never piles up.
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantLocomotion))]
    [DefaultExecutionOrder(60)] // After DigiPhantController.LateUpdate and HippoBehaviour, before ActionCamera.
    public class StandUp : MonoBehaviour
    {
        [Tooltip("How far the body tips back at a full stand, in degrees.")]
        [Range(5, 70)] public float standDegrees = 40;
        [Tooltip("Where the hind feet are, from the body's centre (0) to its back end (1).")]
        [Range(0, 1)] public float pivotTowardsBack = .7f;
        [Tooltip("Seconds to rise or settle: smooths a jerky hand.")]
        [Range(0, 1)] public float smoothing = .15f;
        [Tooltip("Set each frame by ThreePersonRoles (0 to 1).")]
        [System.NonSerialized] public float lift;

        public float Current { get; private set; }

        DigiPhantLocomotion locomotion;
        Transform undoBone, measuredBody;
        Vector3 pivotLocal;
        bool hasPivot;
        float nextMeasure;
        Vector3 undoPosition;
        Quaternion undoRotation;

        void Awake() => locomotion = GetComponent<DigiPhantLocomotion>();

        void Update() => Undo();

        void LateUpdate() => Apply(Time.deltaTime);

        /// Puts the body back where the gait left it before the last Apply.
        public void Undo()
        {
            if (undoBone != null) undoBone.SetLocalPositionAndRotation(undoPosition, undoRotation);
            undoBone = null;
        }

        /// Eases towards `lift` and tips the body back by that much.
        public void Apply(float dt)
        {
            if (locomotion == null) locomotion = GetComponent<DigiPhantLocomotion>();
            float target = Mathf.Clamp01(lift);
            Current = smoothing <= 0 ? target : Mathf.MoveTowards(Current, target, dt / smoothing);
            Transform body = locomotion != null ? locomotion.animationMotionRoot : null;
            Transform travel = locomotion != null && locomotion.travelRoot != null ? locomotion.travelRoot : transform;
            if (body == null) return;
            Vector3 pivot = Pivot(body, travel);
            if (Current < .001f) return;
            Undo();
            undoBone = body;
            undoPosition = body.localPosition;
            undoRotation = body.localRotation;
            // Turning about +right by a positive angle points the nose down, so a negative angle rears up.
            body.RotateAround(pivot, travel.right, -Current * standDegrees);
        }

        // Near the hind feet: back along the heading from the body's centre, at the travel root's height (the ground).
        // Measured while standing on all fours (skinned bounds lag a frame, so measuring mid-stand would drift) and
        // kept in the travel root's space; measured again when the body changes, e.g. the hippo swap.
        Vector3 Pivot(Transform body, Transform travel)
        {
            if (body != measuredBody || !hasPivot || (Current < .05f && Time.realtimeSinceStartup >= nextMeasure))
            {
                var all = new Bounds();
                bool any = false;
                foreach (var r in travel.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                    if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; }
                }
                Vector3 forward = travel.forward;
                float rear = 0;
                if (any)
                {
                    float back = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = all.center + Vector3.Scale(all.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one);
                        back = Mathf.Max(back, Vector3.Dot(travel.position - corner, forward));
                    }
                    rear = Mathf.Lerp(Vector3.Dot(travel.position - all.center, forward), back, pivotTowardsBack);
                }
                pivotLocal = travel.InverseTransformPoint(travel.position - forward * rear);
                measuredBody = body;
                nextMeasure = Time.realtimeSinceStartup + .5f;
                hasPivot = true;
            }
            return travel.TransformPoint(pivotLocal);
        }
    }
}
