// StudentWork: builds Assets/StudentWork/Scenes/CincinnatiHippo.unity from the team scene, so it keeps the
// team's tuned controller, gesture mapping, chase camera and control panel. The elephant is swapped for
// the hippo, the savannah for the Cincinnati course, and the elephant's landmark actions for the escape
// goals. Re-running it rebuilds the scene from scratch (the scene is generated: edit this script instead).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StudentWork.Editor
{
    public static class CincinnatiHippoSceneBuilder
    {
        public const string ScenePath = "Assets/StudentWork/Scenes/CincinnatiHippo.unity";
        const string TeamScenePath = "Assets/StudentWork/Scenes/DigiPhant_Team.unity";
        const string SkyPath = "Assets/StudentWork/CincinnatiHippo/CincinnatiSky.mat";
        const float HippoLength = 4.5f;

        [MenuItem("DigiPhant/Student/Build Cincinnati Hippo Scene")]
        static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                string path = Build();
                EditorSceneManager.OpenScene(path);
                Debug.Log("Cincinnati Hippo scene built: " + path + ". Press Play.");
            }
            catch (InvalidOperationException e) { EditorUtility.DisplayDialog("Cincinnati Hippo", e.Message, "OK"); }
        }

        [MenuItem("DigiPhant/Student/Validate Cincinnati Hippo Scene")]
        static void ValidateFromMenu()
        {
            var scene = SceneManager.GetActiveScene();
            var problems = Validate(scene);
            if (problems.Count == 0) Debug.Log("CINCINNATI_HIPPO_OK: " + scene.path);
            foreach (var p in problems) Debug.LogError("Cincinnati Hippo scene: " + p);
        }

        public static string Build(string modelPath = HippoModelImporter.ModelPath)
        {
            var model = File.Exists(modelPath) ? AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) : null;
            if (model == null)
                throw new InvalidOperationException("Hippo model missing at " + modelPath + ". Put the '3d-hippopotamus-model' folder " +
                    "(team Drive) in Downloads, or set HIPPO_SOURCE, then run Tools/restore_starter.sh and reopen Unity.");
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            foreach (var name in new[] { "walk", "idle", "idle2" })
                if (!clips.ContainsKey(name)) throw new InvalidOperationException("Hippo clip '" + name + "' missing; reimport " + modelPath + ".");

            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(TeamScenePath, ScenePath)) throw new InvalidOperationException("Could not copy " + TeamScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
                if (root.name.StartsWith("Savannah Course") || root.name.StartsWith("Stage")) UnityEngine.Object.DestroyImmediate(root);

            var controller = UnityEngine.Object.FindFirstObjectByType<DigiPhantController>();
            var loco = controller.GetComponent<DigiPhantLocomotion>();
            controller.controls = new BoneControl[0];
            // Elephant-only behaviours: the river level swap and the drink/eat landmark actions.
            foreach (var c in controller.GetComponents<MonoBehaviour>().Where(c => c is HippoRiverLevel || c is ActionCamera).ToArray())
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in controller.GetComponents<LandmarkAction>()) UnityEngine.Object.DestroyImmediate(c);

            // Course, hippo, and wiring.
            var course = new GameObject("Cincinnati Course").AddComponent<CincinnatiCourse>();
            var travel = loco.travelRoot;
            travel.name = "Hippo Travel";
            for (int i = travel.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(travel.GetChild(i).gameObject);
            travel.SetPositionAndRotation(course.StartPosition, course.StartRotation);
            var hippo = (GameObject)PrefabUtility.InstantiatePrefab(model, travel);
            hippo.name = "Hippo";
            FitHippo(hippo.transform);
            var stray = hippo.transform.Find("Sphere.001");
            if (stray != null) stray.gameObject.SetActive(false); // A flat helper disc exported with the model.
            var animator = hippo.GetComponent<Animator>();
            if (animator == null) animator = hippo.AddComponent<Animator>(); // Unity null: `??` would not work here.
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            loco.elephantAnimator = animator;
            loco.animationMotionRoot = hippo.transform.Find("rig.001");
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
            loco.stageRadius = 0; // The course walls limit travel instead.

            HippoGoal Goal(string landmark, string label, string toast, string clip, string reaction, bool finish = false)
            {
                var g = controller.gameObject.AddComponent<HippoGoal>();
                g.landmarkName = landmark; g.goalLabel = label; g.toast = toast; g.clip = clips[clip];
                g.reactionLabel = reaction; g.isFinish = finish;
                return g;
            }
            // The gate roars only once the hippo's nose is in the gateway (the default 1.5 fires two steps after the start).
            Goal(CincinnatiCourse.Gate, "Break out of the zoo", "The hippo is loose!", "idle", "Roar").triggerDistance = .2f;
            Goal(CincinnatiCourse.Fountain, "Splash in the fountain", "Splish splash!", "idle2", "Splash");
            Goal(CincinnatiCourse.ChiliParlor, "Visit the chili parlor", "Three-way, extra cheese!", "idle", "Chomp");
            Goal(CincinnatiCourse.RiverRailing, "Reach the river", null, "idle", "Roar", finish: true).facingAngle = 180;
            controller.gameObject.AddComponent<HippoEscapeGame>();
            var behaviour = controller.gameObject.AddComponent<HippoBehaviour>();
            behaviour.yawn = clips["idle"];
            var bones = hippo.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
            behaviour.tailBones = new[] { "DEF-tail.001", "DEF-tail.002", "DEF-tail.003", "DEF-tail.004" }
                .Where(bones.ContainsKey).Select(n => bones[n]).ToArray();
            behaviour.head = bones.TryGetValue("DEF-spine.006", out var head) ? head : null;

            Light(loco.followCamera);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return ScenePath;
        }

        // Scales the model to HippoLength nose-to-tail, stands it on the ground, centred on the travel root.
        static void FitHippo(Transform hippo)
        {
            hippo.localPosition = Vector3.zero;
            hippo.localRotation = Quaternion.identity;
            hippo.localScale = Vector3.one;
            var bounds = BakedBounds(hippo);
            float scale = HippoLength / Mathf.Max(.01f, bounds.size.z);
            hippo.localScale = Vector3.one * scale;
            bounds = BakedBounds(hippo);
            Vector3 local = hippo.parent.InverseTransformPoint(bounds.center);
            Vector3 bottom = hippo.parent.InverseTransformPoint(bounds.min);
            hippo.localPosition = new Vector3(-local.x, -bottom.y, -local.z);
        }

        static Bounds BakedBounds(Transform hippo)
        {
            var renderer = hippo.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            // Measured on Unity 6000.6: BakeMesh(mesh, true) returns vertices without the renderer's scale, so the
            // full local-to-world matrix applies it once. (The one-argument overload returns them pre-scaled.)
            renderer.BakeMesh(mesh, true);
            var bounds = GeometryUtility.CalculateBounds(mesh.vertices, renderer.transform.localToWorldMatrix);
            UnityEngine.Object.DestroyImmediate(mesh);
            return bounds;
        }

        // Warm afternoon light, a bright cartoon sky and soft distance haze.
        static void Light(Camera camera)
        {
            var sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                sun.color = new Color(1f, .95f, .84f);
                sun.intensity = 1.5f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            }
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetFloat("_SunSize", .05f);
                sky.SetFloat("_AtmosphereThickness", .7f);
                sky.SetColor("_SkyTint", new Color(.45f, .7f, 1f));
                sky.SetColor("_GroundColor", new Color(.55f, .62f, .55f));
                sky.SetFloat("_Exposure", 1.25f);
                AssetDatabase.CreateAsset(sky, SkyPath);
            }
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .74f, .9f);
            RenderSettings.ambientEquatorColor = new Color(.62f, .62f, .58f);
            RenderSettings.ambientGroundColor = new Color(.35f, .38f, .3f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.75f, .85f, .95f);
            RenderSettings.fogStartDistance = 70;
            RenderSettings.fogEndDistance = 260;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.farClipPlane = 400;
            }
        }

        /// Problems that would break the demo; empty when the scene is ready.
        public static List<string> Validate(Scene scene)
        {
            var problems = new List<string>();
            var roots = scene.GetRootGameObjects();
            if (!roots.Any(r => r.GetComponent<CincinnatiCourse>())) problems.Add("no CincinnatiCourse");
            var controller = roots.Select(r => r.GetComponentInChildren<DigiPhantController>()).FirstOrDefault(c => c != null);
            if (controller == null) { problems.Add("no DigiPhantController"); return problems; }
            var loco = controller.GetComponent<DigiPhantLocomotion>();
            if (loco == null) { problems.Add("no DigiPhantLocomotion"); return problems; }
            if (!loco.travelRoot || !loco.elephantAnimator || !loco.animationMotionRoot) problems.Add("locomotion targets not set");
            if (!loco.idle || !loco.walk || !loco.run || !loco.backward || !loco.turnLeft || !loco.turnRight) problems.Add("locomotion clips not set");
            if (!loco.followCamera) problems.Add("no follow camera");
            var goals = controller.GetComponents<HippoGoal>();
            if (goals.Length != 4) problems.Add("expected 4 goals, found " + goals.Length);
            if (goals.Any(g => g.clip == null)) problems.Add("a goal has no reaction clip");
            if (goals.Count(g => g.isFinish) != 1) problems.Add("expected exactly one finish goal");
            if (!controller.GetComponent<HippoEscapeGame>()) problems.Add("no HippoEscapeGame");
            var behaviour = controller.GetComponent<HippoBehaviour>();
            if (!behaviour || !behaviour.yawn) problems.Add("HippoBehaviour or its yawn clip missing");
            if (loco.travelRoot)
                foreach (var r in loco.travelRoot.GetComponentsInChildren<Renderer>())
                    if (r.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                        problems.Add("hippo renderer " + r.name + " has a missing material");
            return problems;
        }
    }
}
