// StudentWork: temporarily hide course objects (trees, landmarks) that block the view
// between the follow camera and the elephant. The Savannah course has no colliders,
// so this tests line-of-sight against renderer bounds instead of physics raycasts.
// Hidden objects keep casting shadows (ShadowsOnly) and reappear once clear.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)] // After ActionCamera, so it tests from where the camera really is.
    public class CameraOcclusionHider : MonoBehaviour
    {
        [Tooltip("Elephant travel root; found from DigiPhantLocomotion when empty.")]
        public Transform target;
        [Tooltip("Roots whose child renderers may be hidden; Savannah course roots are found automatically when empty.")]
        public List<Transform> occluderRoots = new List<Transform>();
        [Tooltip("Seconds an object must be clear before it reappears (prevents flicker).")]
        [Min(0)] public float showDelay = .35f;
        [Tooltip("Shrinks each object's bounding box before testing, so near-misses are not hidden.")]
        [Range(.5f, 1f)] public float boundsScale = .85f;
        [Tooltip("Ignore flat objects (paths, ground markings) shorter than this.")]
        [Min(0)] public float minimumHeight = .4f;

        // One group per tree/landmark: all its renderers hide together.
        class Group { public Renderer[] renderers; public Bounds bounds; }
        readonly List<Group> groups = new List<Group>();
        readonly Dictionary<Renderer, ShadowCastingMode> hidden = new Dictionary<Renderer, ShadowCastingMode>();
        readonly Dictionary<Renderer, float> lastBlocked = new Dictionary<Renderer, float>();
        readonly List<Renderer> targetRenderers = new List<Renderer>();
        readonly List<Renderer> toShow = new List<Renderer>();
        readonly Vector3[] points = new Vector3[5];
        readonly HashSet<Transform> seen = new HashSet<Transform>();

        // Attach automatically in scenes that have both DigiPhant locomotion and a Savannah course.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            var locomotion = FindFirstObjectByType<DigiPhantLocomotion>();
            if (locomotion == null || locomotion.followCamera == null || FindCourseRoots().Count == 0) return;
            if (locomotion.followCamera.GetComponent<CameraOcclusionHider>() == null)
                locomotion.followCamera.gameObject.AddComponent<CameraOcclusionHider>();
        }

        static List<Transform> FindCourseRoots()
        {
            var roots = new List<Transform>();
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name.StartsWith("Savannah Course")) roots.Add(go.transform);
            return roots;
        }

        void Start()
        {
            if (target == null)
            {
                var locomotion = FindFirstObjectByType<DigiPhantLocomotion>();
                if (locomotion != null) target = locomotion.travelRoot;
            }
            if (occluderRoots.Count == 0) occluderRoots = FindCourseRoots();
            foreach (var root in occluderRoots) Collect(root);
            if (target != null) target.GetComponentsInChildren(true, targetRenderers);
        }

        /// Adds scenery created after Start (e.g. a level swap) to the objects that may be hidden.
        public void AddOccluders(Transform root)
        {
            if (root == null) return;
            if (!occluderRoots.Contains(root)) occluderRoots.Add(root);
            Collect(root);
        }

        void Collect(Transform root)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                // Walk up to the largest ancestor below the root that is still a single object (<= 12 renderers).
                Transform owner = r.transform;
                while (owner.parent != null && owner.parent != root &&
                       owner.parent.GetComponentsInChildren<Renderer>(true).Length <= 12)
                    owner = owner.parent;
                if (!seen.Add(owner)) continue;
                var parts = owner.GetComponentsInChildren<Renderer>(true);
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                if (bounds.size.y >= minimumHeight) groups.Add(new Group { renderers = parts, bounds = bounds });
            }
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 eye = transform.position;
            int count = TargetPoints();
            float now = Time.time;
            foreach (var g in groups)
            {
                if (g.renderers[0] == null || !g.renderers[0].gameObject.activeInHierarchy) continue; // e.g. a hidden course
                var b = g.bounds;
                if (b.Contains(eye)) continue;
                b.extents *= boundsScale;
                for (int i = 0; i < count; i++)
                {
                    Vector3 delta = points[i] - eye;
                    float length = delta.magnitude;
                    if (length < .01f) continue;
                    if (b.IntersectRay(new Ray(eye, delta / length), out float distance) && distance < length)
                    {
                        foreach (var r in g.renderers)
                        {
                            if (r == null) continue;
                            lastBlocked[r] = now;
                            if (!hidden.ContainsKey(r))
                            {
                                hidden[r] = r.shadowCastingMode;
                                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                            }
                        }
                        break;
                    }
                }
            }
            toShow.Clear();
            foreach (var pair in hidden)
                if (pair.Key == null || now - lastBlocked[pair.Key] > showDelay) toShow.Add(pair.Key);
            foreach (var r in toShow) Restore(r);
        }

        // Sample the elephant's body: centre, top, and front/back/side extents.
        int TargetPoints()
        {
            bool any = false;
            var bounds = new Bounds(target.position, Vector3.zero);
            foreach (var r in targetRenderers)
                if (r != null && r.enabled) { if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds); }
            if (!any) { points[0] = target.position + Vector3.up; return 1; }
            Vector3 c = bounds.center, e = bounds.extents * .7f;
            Vector3 fwd = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            float reach = Mathf.Max(e.x, e.z);
            points[0] = c;
            points[1] = c + Vector3.up * e.y;
            points[2] = c + fwd * reach;
            points[3] = c - fwd * reach;
            points[4] = c + side * reach * .5f;
            return 5;
        }

        void Restore(Renderer r)
        {
            if (r != null && hidden.TryGetValue(r, out var mode)) r.shadowCastingMode = mode;
            hidden.Remove(r);
            lastBlocked.Remove(r);
        }

        void OnDisable()
        {
            foreach (var pair in hidden) if (pair.Key != null) pair.Key.shadowCastingMode = pair.Value;
            hidden.Clear();
            lastBlocked.Clear();
        }
    }
}
