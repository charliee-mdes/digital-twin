// StudentWork: what every hippo body needs, shared by the Cincinnati scene builder and the river-level swap:
// loading the licensed model (by path in the Editor; in a build, from StudentWorkBuildAssets, which the build
// step fills from the restored model), fitting it to size, the gait settings that make its one walk clip cover every slot, and its
// "alive" behaviour wiring.
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    public static class HippoModel
    {
        public const string ModelPath = "Assets/StudentWork/CincinnatiHippo/Model/Hippo.fbx";
        public const float Length = 4.5f;
        public static readonly string[] RequiredClips = { "walk", "idle", "idle2" };

        /// The model's clips by name (walk, idle, idle2), without Unity's preview clips.
        public static Dictionary<string, AnimationClip> LoadClips(string modelPath)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
#else
            var assets = StudentWorkBuildAssets.Instance;
            return assets == null ? new Dictionary<string, AnimationClip>()
                : assets.hippoClips.Where(c => c != null).ToDictionary(c => c.name);
#endif
        }

        /// Loads the model and its clips; false (with a reason) when it is not restored or not usable.
        public static bool TryLoad(out GameObject model, out Dictionary<string, AnimationClip> clips, out string problem)
        {
            model = null;
            clips = new Dictionary<string, AnimationClip>();
#if UNITY_EDITOR
            if (System.IO.File.Exists(ModelPath)) model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { problem = "hippo model not restored at " + ModelPath + " (Tools/restore_starter.sh)"; return false; }
#else
            var assets = StudentWorkBuildAssets.Instance;
            if (assets != null) model = assets.hippoModel;
            if (model == null) { problem = "hippo model not in this build (it was built without the restored model)"; return false; }
#endif
            var loaded = clips = LoadClips(ModelPath);
            var missing = RequiredClips.Where(n => !loaded.ContainsKey(n)).ToArray();
            problem = missing.Length > 0 ? "hippo clips missing: " + string.Join(", ", missing) + "; reimport " + ModelPath : null;
            return problem == null;
        }

        /// Scales the hippo to `length` nose-to-tail, stands it on the ground, centred on its parent.
        /// Measured in the parent's space, so it works whichever way the parent faces (the river swap
        /// fits the hippo under the elephant's travel root, which can face any direction).
        public static void Fit(Transform hippo, float length = Length)
        {
            hippo.localPosition = Vector3.zero;
            hippo.localRotation = Quaternion.identity;
            hippo.localScale = Vector3.one;
            var bounds = BakedBounds(hippo);
            hippo.localScale = Vector3.one * (length / Mathf.Max(.01f, bounds.size.z));
            bounds = BakedBounds(hippo);
            hippo.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        }

        /// The hippo's posed mesh bounds in its parent's local space.
        public static Bounds BakedBounds(Transform hippo)
        {
            var renderer = hippo.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            // Measured on Unity 6000.6: BakeMesh(mesh, true) returns vertices without the renderer's scale, so the
            // full local-to-world matrix applies it once. (The one-argument overload returns them pre-scaled.)
            renderer.BakeMesh(mesh, true);
            var toParent = hippo.parent != null ? hippo.parent.worldToLocalMatrix : Matrix4x4.identity;
            var bounds = GeometryUtility.CalculateBounds(mesh.vertices, toParent * renderer.transform.localToWorldMatrix);
            Object.DestroyImmediate(mesh);
            return bounds;
        }

        /// Points locomotion's clip slots and rates at the hippo: its one walk clip covers walk, run, turn and
        /// (reversed) backward. Leaves the stage radius alone.
        public static void ApplyGait(DigiPhantLocomotion loco, Dictionary<string, AnimationClip> clips)
        {
            loco.idle = clips["idle2"];
            loco.walk = loco.run = loco.backward = loco.turnLeft = loco.turnRight = clips["walk"];
            loco.walkLeft = loco.walkRight = loco.runLeft = loco.runRight = null;
            loco.walkClipRate = 2.2f;   // The clip's 2.5 s stride is a slow amble; quicker reads better on stage.
            loco.runClipRate = 3.4f;
            loco.turnClipRate = .6f;
            loco.reverseBackwardClip = true;
            loco.walkSpeed = 1.4f;
            loco.runSpeed = 3.2f;
            loco.backwardSpeed = .9f;
        }

        /// Wires the yawn, tail swish and head shake to this hippo instance's bones.
        public static void ConfigureBehaviour(HippoBehaviour behaviour, Dictionary<string, AnimationClip> clips, Transform hippo)
        {
            behaviour.yawn = clips["idle"];
            var bones = new Dictionary<string, Transform>();
            foreach (var t in hippo.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            behaviour.tailBones = new[] { "DEF-tail.001", "DEF-tail.002", "DEF-tail.003", "DEF-tail.004" }
                .Where(bones.ContainsKey).Select(n => bones[n]).ToArray();
            behaviour.head = bones.TryGetValue("DEF-spine.006", out var head) ? head : null;
            behaviour.spine = bones.TryGetValue("DEF-spine", out var spine) ? spine : null; // The tail is the root of this rig's spine chain.
        }
    }
}
