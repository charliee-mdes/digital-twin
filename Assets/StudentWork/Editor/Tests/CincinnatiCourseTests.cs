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
        public void NoBuildingStandsWhereTheHippoWalks()
        {
            // Nothing the hippo's body could touch (0.3 to 2.8 units up) may stand in the walkable area.
            // Simple shapes (boxes, cylinders, balls) are checked over their whole footprint; merged meshes such
            // as the fence by their vertices, because their bounds cover the whole zoo.
            Transform fountain = course.Landmark(CincinnatiCourse.Fountain);
            foreach (var f in course.GetComponentsInChildren<MeshFilter>())
            {
                if (f.transform.IsChildOf(fountain)) continue; // Blocked by its own circle.
                string name = f.transform.parent.name + "/" + f.name;
                var b = WorldBounds(f); // Renderer.bounds is stale for objects just made in edit mode.
                if (b.max.y < .3f || b.min.y > 2.8f) continue;
                if (f.sharedMesh.vertexCount <= 600) // Built-in primitives.
                {
                    for (float x = b.min.x + .05f; x < b.max.x; x += .25f)
                        for (float z = b.min.z + .05f; z < b.max.z; z += .25f)
                            Assert.IsFalse(course.IsWalkable(new Vector3(x, 0, z)), name + " stands in the walkable area at " + new Vector2(x, z));
                    continue;
                }
                foreach (var v in f.sharedMesh.vertices)
                {
                    Vector3 p = f.transform.TransformPoint(v);
                    if (p.y < .3f || p.y > 2.8f) continue;
                    Assert.IsFalse(course.IsWalkable(p), name + " stands in the walkable area at " + new Vector2(p.x, p.z));
                }
            }
        }

        static Bounds WorldBounds(MeshFilter f)
        {
            Bounds local = f.sharedMesh.bounds;
            var b = new Bounds(f.transform.TransformPoint(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(f.transform.TransformPoint(local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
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
