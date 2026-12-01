using System.Linq;
using NUnit.Framework;
using StudentWork.Editor;
using UnityEditor;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class HippoModelImportTests
    {
        [SetUp]
        public void RequireModel()
        {
            if (!System.IO.File.Exists(HippoModelImporter.ModelPath))
                Assert.Ignore("Hippo model not restored (Tools/restore_starter.sh).");
        }

        [Test]
        public void ClipsAreNamedAndLooping()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(HippoModelImporter.ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            CollectionAssert.AreEquivalent(new[] { "walk", "idle", "idle2" }, clips.Keys);
            foreach (var c in clips.Values) Assert.IsTrue(c.isLooping, c.name + " should loop");
            Assert.That(clips["walk"].length, Is.EqualTo(4.96f).Within(.1f));
        }

        [Test]
        public void ImportedAsGenericRig()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(HippoModelImporter.ModelPath);
            Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);
        }

        [Test]
        public void HippoMaterialUsesTextures()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(HippoModelImporter.MaterialPath);
            Assert.IsNotNull(material, "Hippo.mat missing");
            Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
            Assert.IsNotNull(material.GetTexture("_BaseMap"), "albedo");
            Assert.IsNotNull(material.GetTexture("_BumpMap"), "normal");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HippoModelImporter.ModelPath);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                Assert.IsTrue(r.sharedMaterials.All(m => m == material), r.name + " not using Hippo.mat");
        }
    }
}
