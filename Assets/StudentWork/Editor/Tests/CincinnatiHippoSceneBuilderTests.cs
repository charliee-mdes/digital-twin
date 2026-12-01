using System;
using System.Linq;
using DigiPhant;
using NUnit.Framework;
using StudentWork.Editor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudentWork.Editor.Tests
{
    public class CincinnatiHippoSceneBuilderTests
    {
        [TearDown] public void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void MissingModelMessage()
        {
            var e = Assert.Throws<InvalidOperationException>(() => CincinnatiHippoSceneBuilder.Build("Assets/Nope/Hippo.fbx"));
            StringAssert.Contains("Tools/restore_starter.sh", e.Message);
        }

        [Test]
        public void BuildCreatesSceneWithWiring()
        {
            if (!System.IO.File.Exists(HippoModelImporter.ModelPath)) Assert.Ignore("Hippo model not restored.");
            string path = CincinnatiHippoSceneBuilder.Build();
            Assert.AreEqual(CincinnatiHippoSceneBuilder.ScenePath, path);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            CollectionAssert.IsEmpty(CincinnatiHippoSceneBuilder.Validate(scene));

            var roots = scene.GetRootGameObjects();
            Assert.IsFalse(roots.Any(r => r.name.StartsWith("Savannah Course")), "savannah removed");
            Assert.IsNotNull(roots.SingleOrDefault(r => r.GetComponent<CincinnatiCourse>()), "course present");
            var controls = roots.Select(r => r.GetComponent<DigiPhantController>()).Single(c => c != null);
            CollectionAssert.IsEmpty(controls.controls, "no body-part controls for the hippo");
            Assert.IsNull(controls.GetComponent<HippoRiverLevel>());
            Assert.IsNull(controls.GetComponent<WaterBasinDrink>());

            var loco = controls.GetComponent<DigiPhantLocomotion>();
            Assert.AreEqual("walk", loco.walk.name);
            Assert.AreEqual("idle2", loco.idle.name);
            Assert.AreSame(loco.walk, loco.backward);
            Assert.IsTrue(loco.reverseBackwardClip);
            Assert.AreEqual(0, loco.stageRadius);
            Assert.AreEqual(4, controls.GetComponents<HippoGoal>().Length);
            Assert.AreEqual(1, controls.GetComponents<HippoGoal>().Count(g => g.isFinish));
            Assert.AreEqual("idle", controls.GetComponent<HippoBehaviour>().yawn.name);
            Assert.AreEqual("DEF-spine", controls.GetComponent<HippoBehaviour>().spine.name, "tail swish must keep the body still");

            // The hippo stands on the ground at the start, about 4.5 units long, facing the gate.
            var renderer = loco.travelRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            renderer.BakeMesh(mesh, true);
            var bounds = GeometryUtility.CalculateBounds(mesh.vertices, renderer.transform.localToWorldMatrix);
            UnityEngine.Object.DestroyImmediate(mesh);
            Assert.That(bounds.size.z, Is.EqualTo(4.5f).Within(.3f));
            Assert.That(bounds.min.y, Is.EqualTo(0).Within(.05f));
            Assert.That(loco.travelRoot.position.z, Is.EqualTo(-24).Within(.01f));
            var eyes = loco.travelRoot.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Sphere.001");
            Assert.AreEqual("DEF-spine.006", eyes.parent.name, "eyes must follow the head");
            Assert.IsTrue(eyes.gameObject.activeSelf);
        }
    }
}
