using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class FionaMemorialTests
    {
        TestRig rig;
        Transform course, finish;
        FionaMemorial memorial;
        FionaMemorialVisit visit;

        [SetUp]
        public void Build()
        {
            rig = new TestRig();
            course = new GameObject("Savannah Course").transform;
            // The real course's finish: the last stretch runs from (14, 0, 18) to (-16, 0, 18), heading -x.
            finish = new GameObject("04 Finish marker").transform;
            finish.SetParent(course, false);
            finish.SetLocalPositionAndRotation(new Vector3(-16, 0, 18), Quaternion.LookRotation(Vector3.left));
            memorial = FionaMemorial.Build(course, finish, rig.locomotion);
            visit = rig.root.GetComponent<FionaMemorialVisit>();
            visit.loadScene = false;
            TestRig.Call(visit, "Awake");
            TestRig.Call(visit, "Start");
            rig.Step();
        }

        [TearDown]
        public void Destroy()
        {
            Object.DestroyImmediate(course.gameObject);
            rig.Dispose();
        }

        [Test]
        public void StandsPastTheFinishFacingTheCourse()
        {
            Assert.AreSame(course, memorial.transform.parent, "hides with the savannah course in the river level");
            Assert.That(Vector3.Distance(new Vector3(-16 - FionaMemorial.BeyondFinish, 0, 18), memorial.transform.position), Is.LessThan(1e-3f));
            Assert.That(Vector3.Angle(Vector3.right, memorial.transform.forward), Is.LessThan(.1f), "faces back along the course");
            var text = memorial.GetComponentsInChildren<TextMesh>().Select(t => t.text).ToArray();
            CollectionAssert.Contains(text, "FIONA");
            Assert.AreSame(memorial.transform, visit.landmark);
            Assert.IsNotNull(visit.clip, "needs an animation to play at the memorial");
            Assert.IsNull(FionaMemorial.BuildInActiveScene(), "only built once (and not without a course in the scene)");
        }

        [Test]
        public void HippoStatuesLieOnThePad()
        {
            if (!System.IO.File.Exists(HippoModel.ModelPath)) Assert.Ignore("Hippo model not restored.");
            var statues = memorial.GetComponentsInChildren<Transform>().Where(t => t.name == "Hippo statue").ToArray();
            Assert.AreEqual(2, statues.Length);
            foreach (var s in statues)
            {
                Assert.That(s.parent.localPosition.y, Is.LessThan(-.1f), s.parent.name + ": legs sunk below the pad, like the bronze");
                Assert.That(s.GetComponentInChildren<Renderer>().sharedMaterial.name, Is.EqualTo("Statue stone"));
            }
            Assert.IsTrue(HippoModel.TryLoad(out var model, out var clips, out _));
            var probe = Object.Instantiate(model);
            try
            {
                float t = FionaMemorial.WidestMouth(probe, clips["idle"]);
                Assert.That(t, Is.GreaterThan(0).And.LessThanOrEqualTo(clips["idle"].length), "the yawn's widest moment");
                // Posing must move the bones (it goes through a playable graph so it also works in builds).
                var bones = probe.GetComponentsInChildren<Transform>(true);
                FionaMemorial.Pose(probe, clips["idle"], 0);
                var start = bones.Select(b => b.localRotation).ToArray();
                FionaMemorial.Pose(probe, clips["idle"], t);
                float moved = bones.Select((b, i) => Quaternion.Angle(start[i], b.localRotation)).Max();
                Assert.That(moved, Is.GreaterThan(5f), "posing the statue at the yawn moves its bones");
            }
            finally { Object.DestroyImmediate(probe); }
        }

        void Visit(Vector3 position, Vector3 facing, int frames = 300)
        {
            rig.root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            for (int i = 0; i < frames && !visit.Opened; i++) { TestRig.Call(visit, "Update"); rig.Step(); }
        }

        [Test]
        public void FacingTheMemorialPlaysThenOpensTheZoo()
        {
            // The plaque's front is at x = -22 + 3.35; the test puppet reaches 1 unit ahead of its centre.
            Visit(new Vector3(-17.2f, 0, 18), Vector3.left);
            Assert.IsTrue(visit.Opened);
        }

        [Test]
        public void NothingWhenFacingAwayOrStillOnTheCourse()
        {
            Visit(new Vector3(-17.2f, 0, 18), Vector3.right, 30);
            Visit(new Vector3(-12, 0, 18), Vector3.left, 30);
            Assert.IsFalse(visit.Opened);
            Assert.IsFalse(visit.IsPlaying);
        }

        [Test]
        public void HiddenMemorialDoesNotTrigger()
        {
            course.gameObject.SetActive(false); // The river level hides the course, memorial and all.
            TestRig.Call(memorial, "OnDisable");
            Assert.IsFalse(visit.enabled);
        }
    }
}
