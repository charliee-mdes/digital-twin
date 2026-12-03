// StudentWork: import settings for the Cincinnati Hippo model. The model is a licensed asset kept out of
// Git (Tools/restore_starter.sh copies it in), so its settings live here rather than in committed .meta
// files: a Generic rig, the three takes named walk / idle / idle2 and looping, the empty Blender action
// dropped, and every renderer using Hippo.mat (URP Lit built from the model's texture set).
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StudentWork.Editor
{
    public class HippoModelImporter : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/StudentWork/CincinnatiHippo/Model";
        public const string ModelPath = HippoModel.ModelPath; // Under ModelFolder.
        public const string MaterialPath = ModelFolder + "/Hippo.mat";
        const string TexturePrefix = ModelFolder + "/Textures/KudaNilTexture_Material_";
        static readonly string[] Takes = { "walk", "idle", "idle2" };

        bool IsModel => assetPath == ModelPath;

        void OnPreprocessModel()
        {
            if (!IsModel) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!IsModel) return;
            var importer = (ModelImporter)assetImporter;
            importer.clipAnimations = importer.defaultClipAnimations
                .Select(c => { c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1); return c; })
                .Where(c => Takes.Contains(c.name))
                .Select(c => { c.loopTime = true; c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true; return c; })
                .ToArray();
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsModel) return;
            context.DependsOnSourceAsset(MaterialPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) return; // Created after the textures import; the model is then reimported.
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexturePrefix)) return;
            var importer = (TextureImporter)assetImporter;
            bool linear = !assetPath.EndsWith("AlbedoTransparency.png");
            importer.textureType = assetPath.EndsWith("Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !linear;
            importer.maxTextureSize = 2048;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!imported.Any(p => p.StartsWith(TexturePrefix) || p == ModelPath)) return;
            if (File.Exists(MaterialPath) || !File.Exists(ModelPath)) return;
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePrefix + "AlbedoTransparency.png");
            if (albedo == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            var material = new Material(shader) { name = "Hippo" };
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", Color.white);
            void Map(string property, string suffix, string keyword)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePrefix + suffix);
                if (texture == null) return;
                material.SetTexture(property, texture);
                material.EnableKeyword(keyword);
            }
            Map("_BumpMap", "Normal.png", "_NORMALMAP");
            Map("_MetallicGlossMap", "MetallicSmoothness.png", "_METALLICSPECGLOSSMAP");
            Map("_OcclusionMap", "AO.png", "_OCCLUSIONMAP");
            material.SetFloat("_Smoothness", .45f);
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        }
    }
}
