// StudentWork: walking up to the Fiona memorial and facing it has the elephant trumpet for her, then opens the
// Cincinnati Hippo scene. Added and pointed at the memorial by FionaMemorial when Play starts.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentWork
{
    public class FionaMemorialVisit : LandmarkAction
    {
        public const string ScenePath = "Assets/StudentWork/Scenes/CincinnatiHippo.unity";
        public const string TrumpetPath = "Assets/Elephant/Animations/elephant@trumpet.fbx";

        protected override string ActionLabel => "Trumpet for Fiona";
        protected override string DefaultLandmarkName => FionaMemorial.RootName;

        /// Set when the visit has asked for the Cincinnati scene (tests check this instead of loading it).
        public bool Opened { get; private set; }
        /// Tests turn this off so the visit doesn't actually change scenes.
        public bool loadScene = true;

        void Awake()
        {
            triggerDistance = 1;
            if (clip == null) clip = Trumpet();
            ActionFinished += Open;
        }

        AnimationClip Trumpet()
        {
#if UNITY_EDITOR
            foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(TrumpetPath))
                if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
#else
            var assets = StudentWorkBuildAssets.Instance;
            if (assets != null && assets.trumpet != null) return assets.trumpet;
#endif
            // No trumpet clip: borrow another landmark's animation (e.g. drinking) so the visit still plays.
            foreach (var other in GetComponents<LandmarkAction>())
                if (other != this && other.clip != null) return other.clip;
            Debug.LogWarning("FionaMemorialVisit: no animation to play at the memorial, so it can't open the zoo scene.");
            return null;
        }

        void Open()
        {
            if (Opened || !isActiveAndEnabled) return;
            Opened = true;
            if (!loadScene) return;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(System.IO.Path.GetFileNameWithoutExtension(ScenePath)); // Needs the scene in Build Settings.
#endif
        }
    }
}
