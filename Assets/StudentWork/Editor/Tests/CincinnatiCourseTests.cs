using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class CincinnatiCourseTests
    {
        CincinnatiCourse course;
        [SetUp] public void Build() { course = new GameObject("Course").AddComponent<CincinnatiCourse>(); course.Build(); }
        [TearDown] public void Destroy() { course.Clear(); Object.DestroyImmediate(course.gameObject); }

        [TestCase(CincinnatiCourse.Gate)]
        [TestCase(CincinnatiCourse.Fountain)]
        [TestCase(CincinnatiCourse.ChiliParlor)]
        [TestCase(CincinnatiCourse.RiverRailing)]
        public void BuildsLandmark(string name)
        {
            var landmark = course.Landmark(name);
            Assert.IsNotNull(landmark, name);
            Assert.IsNotEmpty(landmark.GetComponentsInChildren<Renderer>(), name + " has no renderers");
        }

        [Test]
        public void BuildIsIdempotent()
        {
            int children = course.transform.childCount;
            course.Build();
            Assert.AreEqual(children, course.transform.childCount);
        }

        [Test]
        public void StartIsInsideEnclosure()
        {
            Vector3 start = course.StartPosition;
            Assert.AreEqual(start, course.Clamp(start, start));
            Assert.That(start.z, Is.InRange(-33f, -19.5f));
            Assert.That(Vector3.Dot(course.StartRotation * Vector3.forward, Vector3.forward), Is.GreaterThan(.99f));
        }

        [Test]
        public void ClampKeepsHippoInsideEnclosure()
        {
            Vector3 start = course.StartPosition;
            Vector3 result = course.Clamp(start, start + new Vector3(0, 0, -40));
            Assert.AreEqual(start, result);
        }

        [Test]
        public void ClampSlidesAlongWall()
        {
            var from = new Vector3(3.4f, 0, -8);
            var result = course.Clamp(from, new Vector3(3.7f, 0, -7.7f));
            Assert.That(result.x, Is.EqualTo(3.4f).Within(1e-4f), "should not pass the street wall");
            Assert.That(result.z, Is.EqualTo(-7.7f).Within(1e-4f), "should keep moving along the wall");
        }

        [Test]
        public void FountainBlocksTheHippo()
        {
            Vector3 fountain = course.Landmark(CincinnatiCourse.Fountain).position;
            var from = fountain + new Vector3(0, 0, -6);
            Vector3 result = course.Clamp(from, fountain);
            Assert.AreEqual(from, result);
        }

        [Test]
        public void StartAttachesOcclusionHidingForBuildings()
        {
            var rig = new TestRig();
            var cam = new GameObject("Cam").AddComponent<Camera>();
            rig.locomotion.followCamera = cam;
            try
            {
                TestRig.Call(course, "Start");
                var hider = cam.GetComponent<CameraOcclusionHider>();
                Assert.IsNotNull(hider);
                CollectionAssert.IsSubsetOf(course.Occluders, hider.occluderRoots);
            }
            finally { rig.Dispose(); Object.DestroyImmediate(cam.gameObject); }
        }

        [Test]
        public void ClampAllowsLeavingFromOutside()
        {
            // A hippo placed outside the walkable area (e.g. moved in the editor) is never frozen.
            var outside = new Vector3(100, 0, 100);
            Assert.AreEqual(outside + Vector3.forward, course.Clamp(outside, outside + Vector3.forward));
        }
    }
}
