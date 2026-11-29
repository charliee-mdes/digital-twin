// StudentWork: when the elephant walks up to the Savannah water basin and faces it,
// it stops and plays the drink animation. The course has no colliders, so the trigger
// tests the elephant's front against the basin's renderer bounds on the ground plane.
// It re-arms once the elephant has walked away, so each visit drinks once.
using DigiPhant;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantLocomotion))]
    public class WaterBasinDrink : MonoBehaviour
    {
        public AnimationClip drinkClip;
        [Tooltip("Water basin root; found by name under the Savannah course when empty.")]
        public Transform basin;
        public string basinName = "Water basin";
        [Tooltip("How close the elephant's front must get to the basin's edge.")]
        [Min(0)] public float triggerDistance = 1.5f;
        [Tooltip("The elephant must face the basin within this angle.")]
        [Range(10, 180)] public float facingAngle = 70;
        [Tooltip("Extra distance the elephant must walk away before it can drink again.")]
        [Min(0)] public float rearmDistance = 2;
        [Min(1)] public int drinkRepeats = 1;

        DigiPhantLocomotion locomotion;
        Bounds basinBounds;
        float frontReach;
        bool ready, armed = true;

        void Start()
        {
            locomotion = GetComponent<DigiPhantLocomotion>();
            if (basin == null) basin = FindBasin();
            if (basin == null) { Debug.LogWarning("WaterBasinDrink: no water basin found in the scene."); return; }
            var renderers = basin.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Debug.LogWarning("WaterBasinDrink: the basin has no renderers."); return; }
            basinBounds = renderers[0].bounds;
            foreach (var r in renderers) basinBounds.Encapsulate(r.bounds);
            ready = true;
        }

        Transform FindBasin()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("Savannah Course"))
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name.EndsWith(basinName)) return t;
            return null;
        }

        void Update()
        {
            if (!ready || drinkClip == null || locomotion.travelRoot == null || !locomotion.AnimationActive) return;
            if (frontReach <= 0) frontReach = MeasureFrontReach();
            Transform root = locomotion.travelRoot;
            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            Vector3 front = root.position + forward * frontReach;
            float gap = FlatDistanceToBasin(front);
            if (!armed)
            {
                if (gap > triggerDistance + rearmDistance) armed = true;
                return;
            }
            if (gap > triggerDistance || locomotion.ActionPlaying) return;
            Vector3 toBasin = Vector3.ProjectOnPlane(basinBounds.center - root.position, Vector3.up);
            if (Vector3.Angle(forward, toBasin) > facingAngle) return;
            if (locomotion.PlayAction(drinkClip, "Drinking", drinkRepeats)) armed = false;
        }

        // Distance on the ground plane from a point to the basin's footprint (zero inside it).
        float FlatDistanceToBasin(Vector3 point)
        {
            Vector3 min = basinBounds.min, max = basinBounds.max;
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
