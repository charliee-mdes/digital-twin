// StudentWork: assets that the Editor loads by path (AssetDatabase) but a standalone build can't, so the build
// step writes them into Resources/StudentWorkBuildAssets.asset (StudentWork.Editor.StandaloneBuild): the
// restored hippo model and its clips, the elephant's trumpet, and shaders only found by name at runtime.
using UnityEngine;

namespace StudentWork
{
    public class StudentWorkBuildAssets : ScriptableObject
    {
        public const string ResourceName = "StudentWorkBuildAssets";

        public GameObject hippoModel;
        public AnimationClip[] hippoClips = new AnimationClip[0];
        public AnimationClip trumpet;
        [Tooltip("Shaders found with Shader.Find at runtime; referencing them here keeps them in the build.")]
        public Shader[] shaders = new Shader[0];

        static StudentWorkBuildAssets loaded;
        /// The build's copy, or null in the Editor before a build and in builds made without it.
        public static StudentWorkBuildAssets Instance => loaded != null ? loaded : loaded = Resources.Load<StudentWorkBuildAssets>(ResourceName);
    }
}
