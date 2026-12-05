// StudentWork: a memorial to Fiona the hippo just past the savannah's finish arch, after the hippo statue
// memorial: a stone hippo with her mouth wide open and a smaller one resting beside her, lying on a blue
// pad with bouquets and a card, under a wooden pergola wrapped in string lights, with a plaque in front.
// Walking up to it and facing it (FionaMemorialVisit) has the elephant trumpet, then opens the Cincinnati
// Hippo scene. Built in code at Play and parented to the savannah course, so it hides with the course in the
// river level. The statues use the licensed hippo model (editor only); without it the rest is still built.
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace StudentWork
{
    public class FionaMemorial : MonoBehaviour
    {
        public const string RootName = "Fiona memorial";
        /// Distance past the finish arch, along the course's last stretch.
        public const float BeyondFinish = 6;

        CourseKit kit;
        FionaMemorialVisit visit;
        readonly List<Object> created = new List<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            BuildInActiveScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BuildInActiveScene();

        /// Builds the memorial at the finish of the savannah course in the active scene (once), with its trigger.
        public static FionaMemorial BuildInActiveScene()
        {
            Transform course = null;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("Savannah Course")) course = root.transform;
            var finish = course != null ? Find(course, "04 Finish marker") : null;
            var locomotion = FindFirstObjectByType<DigiPhantLocomotion>();
            if (finish == null || locomotion == null || course.Find(RootName) != null) return null;
            return Build(course, finish, locomotion);
        }

        public static FionaMemorial Build(Transform course, Transform finish, DigiPhantLocomotion locomotion)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(finish.forward, Vector3.up).normalized;
            var root = new GameObject(RootName).transform;
            root.SetParent(course, true);
            // Local +z faces back along the course, towards the arriving animal.
            root.SetPositionAndRotation(new Vector3(finish.position.x, course.position.y, finish.position.z) + ahead * BeyondFinish,
                Quaternion.LookRotation(-ahead, Vector3.up));
            var memorial = root.gameObject.AddComponent<FionaMemorial>();
            memorial.kit = new CourseKit();
            memorial.BuildParts();
            if (!locomotion.TryGetComponent(out memorial.visit)) memorial.visit = locomotion.gameObject.AddComponent<FionaMemorialVisit>();
            memorial.visit.SetLandmark(root);
            var actionCamera = locomotion.GetComponent<ActionCamera>();
            if (actionCamera != null) actionCamera.Register(memorial.visit);
            return memorial;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // The trigger only works while the memorial is showing (the river level hides the course).
        void OnEnable() { if (visit != null) visit.enabled = true; }
        void OnDisable() { if (visit != null) visit.enabled = false; }

        void OnDestroy()
        {
            kit?.DestroyAll();
            foreach (var o in created) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        }

        void BuildParts()
        {
            var t = transform;
            Color stone = CourseKit.Hex("5a5853"), wood = CourseKit.Hex("8c6a46"), pad = CourseKit.Hex("1f3a63");

            // Blue rubber pad the statues lie on.
            kit.Cylinder(t, "Pad", Vector3.zero, 3.3f, .06f, pad, .05f);

            // Statues: Fiona's mother with her mouth wide open (left, as seen arriving), and Fiona resting (right).
            Statue("Statue (mouth open)", new Vector3(.9f, 0, .2f), 95, 3.6f, "idle", true, stone);
            Statue("Statue (resting)", new Vector3(-1.7f, 0, -.5f), 80, 2.9f, "idle2", false, stone);

            // Bouquets and a card laid along the statues, and a single pink flower.
            Bouquet(new Vector3(1.7f, .12f, 1.05f), 20, new[] { "f2a93b", "e8534a", "f7d64a" });
            Bouquet(new Vector3(.3f, .12f, 1.15f), -10, new[] { "ffffff", "f4f1e8", "ffffff" });
            Bouquet(new Vector3(-1.1f, .12f, .75f), 35, new[] { "ffffff", "f7f3d0", "ffffff" });
            Bouquet(new Vector3(-2.4f, .12f, .55f), -25, new[] { "f06fa4", "e84f8a", "f9a3c6" });
            kit.Box(t, "Card", new Vector3(-.4f, .05f, 1.35f), new Vector3(.45f, .02f, .32f), CourseKit.Hex("fbfaf5"), 12);

            // Plaque in front, readable from the course.
            kit.Box(t, "Plaque stone", new Vector3(0, .45f, 3.2f), new Vector3(2.6f, .9f, .3f), stone, 0, .3f);
            kit.Label(t, "IN LOVING MEMORY OF", new Vector3(0, .72f, 3.36f), 180, .13f, CourseKit.Hex("f4efe2"));
            kit.Label(t, "FIONA", new Vector3(0, .47f, 3.36f), 180, .34f, CourseKit.Hex("f4efe2"));
            kit.Label(t, "the hippo who stole our hearts", new Vector3(0, .2f, 3.36f), 180, .12f, CourseKit.Hex("f4efe2"));

            // Pergola behind, its posts wrapped in warm string lights.
            var batch = new CourseKit.Batch();
            var lights = new CourseKit.Batch();
            for (int i = 0; i < 5; i++)
            {
                var post = new Vector3(-4 + i * 2, 0, -3.2f);
                kit.AddBox(batch, post + Vector3.up * 1.9f, new Vector3(.28f, 3.8f, .28f));
                for (int k = 0; k < 14; k++)
                {
                    float a = k * 2.1f, y = .3f + k * .25f;
                    kit.AddBox(lights, post + new Vector3(Mathf.Cos(a) * .19f, y, Mathf.Sin(a) * .19f), Vector3.one * .06f);
                }
            }
            kit.AddBox(batch, new Vector3(0, 3.9f, -3.2f), new Vector3(8.6f, .24f, .3f));
            for (int i = 0; i < 5; i++) kit.AddBox(batch, new Vector3(-4 + i * 2, 4.08f, -2.6f), new Vector3(.18f, .14f, 1.8f));
            kit.Merge(t, "Pergola", batch, wood);
            kit.Merge(t, "String lights", lights, CourseKit.Hex("fff2c4"), glow: true);
        }

        void Bouquet(Vector3 position, float yaw, string[] colors)
        {
            var b = kit.Group(transform, "Bouquet", position, yaw);
            // Lying on its side: stems point along -x, blooms gather at +x.
            kit.Rod(b, "Stems", new Vector3(-.6f, 0, 0), new Vector3(.1f, 0, 0), .06f, CourseKit.Hex("4f8a3a"));
            kit.Shape(b, "Wrap", kit.CylinderMesh, new Vector3(-.12f, 0, 0), new Vector3(.13f, .16f, .13f),
                kit.Mat(CourseKit.Hex("f3f1ea"), .4f), Quaternion.Euler(0, 0, 90));
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = i == 0 ? 0 : .13f + .04f * (i % 2);
                kit.Ball(b, "Bloom", new Vector3(.16f + .05f * (i % 3), Mathf.Sin(a) * r, Mathf.Cos(a) * r), Vector3.one * .2f,
                    CourseKit.Hex(colors[i % colors.Length]));
                if (i % 3 == 1) kit.Ball(b, "Leaf", new Vector3(.05f, Mathf.Sin(a) * .16f, Mathf.Cos(a) * .16f),
                    new Vector3(.18f, .05f, .1f), CourseKit.Hex("5c9a45"));
            }
        }

        void Statue(string name, Vector3 position, float yaw, float length, string clipName, bool mouthOpen, Color stone)
        {
            if (!HippoModel.TryLoad(out var model, out var clips, out var problem))
            {
                if (mouthOpen) Debug.Log("Fiona memorial: built without the hippo statues: " + problem + ".");
                return;
            }
            var holder = kit.Group(transform, name, position, yaw);
            var statue = Instantiate(model, holder);
            statue.name = "Hippo statue";
            var clip = clips[clipName];
            Pose(statue, clip, mouthOpen ? WidestMouth(statue, clip) : 0);
            HippoModel.Fit(statue.transform, length);
            // Lying down, like the bronze: sink the legs below the pad so the belly rests on it.
            float height = HippoModel.BakedBounds(statue.transform).size.y;
            holder.localPosition = position + Vector3.down * height * .34f;

            Material source = null;
            foreach (var r in statue.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial != null) { source = r.sharedMaterial; break; }
            var material = new Material(kit.Mat(stone, .25f)) { name = "Statue stone" };
            created.Add(material);
            if (source != null && source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null)
            {
                material.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                material.EnableKeyword("_NORMALMAP");
            }
            foreach (var r in statue.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
        }

        /// Poses `hippo` at `time` in `clip`. AnimationClip.SampleAnimation only works on Generic clips inside the
        /// Editor, so this evaluates a one-off playable graph through the model's Animator, which also works in builds.
        public static void Pose(GameObject hippo, AnimationClip clip, float time)
        {
            var animator = hippo.GetComponent<Animator>();
            if (animator == null) animator = hippo.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.enabled = true; // A disabled Animator ignores the graph; a previous Pose call disables it.
            var graph = PlayableGraph.Create("Statue pose");
            try
            {
                var output = AnimationPlayableOutput.Create(graph, "Pose", animator);
                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetTime(time);
                output.SetSourcePlayable(playable);
                graph.Evaluate();
            }
            finally { graph.Destroy(); }
            animator.enabled = false; // Keep the evaluated pose; nothing else animates a statue.
        }

        /// The time in the yawn `clip` when the mouth is widest: the jaw is taken to be the bone under the head
        /// that the clip turns furthest from its starting pose.
        public static float WidestMouth(GameObject hippo, AnimationClip clip)
        {
            const int Samples = 40;
            Transform head = null;
            foreach (var t in hippo.GetComponentsInChildren<Transform>(true)) if (t.name == "DEF-spine.006") head = t;
            var bones = (head != null ? head : hippo.transform).GetComponentsInChildren<Transform>(true);
            Pose(hippo, clip, 0);
            var rest = new Quaternion[bones.Length];
            for (int b = 0; b < bones.Length; b++) rest[b] = bones[b].localRotation;
            int jaw = -1;
            float best = 0, widest = 0;
            for (int i = 1; i <= Samples; i++)
            {
                float time = clip.length * i / Samples;
                Pose(hippo, clip, time);
                for (int b = 1; b < bones.Length; b++) // Not the head itself: the whole head nods during a yawn.
                {
                    float angle = Quaternion.Angle(rest[b], bones[b].localRotation);
                    if (angle > widest) { widest = angle; best = time; jaw = b; }
                }
            }
            return jaw < 0 ? clip.length * .5f : best;
        }
    }
}
