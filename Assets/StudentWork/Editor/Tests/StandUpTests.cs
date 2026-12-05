using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class StandUpTests
    {
        TestRig rig;
        StandUp stand;
        Transform nose, hindFoot;

        [SetUp]
        public void Build()
        {
            rig = new TestRig();
            // A 2-unit-long body on the ground, facing +z, under the gait's motion root.
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            body.SetParent(rig.motion, false);
            body.localPosition = new Vector3(0, .5f, 0);
            body.localScale = new Vector3(1, 1, 2);
            nose = new GameObject("Nose").transform; nose.SetParent(rig.motion, false); nose.localPosition = new Vector3(0, 1, 1);
            hindFoot = new GameObject("Hind foot").transform; hindFoot.SetParent(rig.motion, false); hindFoot.localPosition = new Vector3(0, 0, -.7f);
            stand = rig.root.AddComponent<StandUp>();
            stand.smoothing = 0;
            stand.standDegrees = 40;
            stand.pivotTowardsBack = .7f;
        }

        [TearDown] public void Destroy() => rig.Dispose();

        [Test]
        public void RaisedHandRearsTheFrontUpOnTheHindFeet()
        {
            Vector3 noseRest = nose.position, footRest = hindFoot.position;
            stand.Apply(.02f);
            Assert.That(Vector3.Distance(noseRest, nose.position), Is.LessThan(1e-4f), "no lift: on all fours");
            stand.lift = 1;
            stand.Apply(.02f);
            Assert.That(nose.position.y - noseRest.y, Is.GreaterThan(.5f), "the front rises");
            Assert.That(Vector3.Distance(footRest, hindFoot.position), Is.LessThan(1e-3f), "the hind feet stay put");
            Assert.That(Mathf.Abs(nose.position.x - noseRest.x), Is.LessThan(1e-4f), "straight up, not sideways");
        }

        [Test]
        public void EachFramesStandIsUndoneSoItNeverPilesUp()
        {
            Vector3 noseRest = nose.position;
            stand.lift = 1;
            stand.Apply(.02f);
            Vector3 once = nose.position;
            for (int frame = 0; frame < 50; frame++) { stand.Undo(); stand.Apply(.02f); }
            Assert.That(Vector3.Distance(once, nose.position), Is.LessThan(1e-4f), "same pose every frame");
            stand.Undo();
            Assert.That(Vector3.Distance(noseRest, nose.position), Is.LessThan(1e-4f), "back to the gait's pose");
        }

        [Test]
        public void HalfARaiseIsAHalfStand()
        {
            Vector3 noseRest = nose.position;
            stand.lift = 1; stand.Apply(.02f);
            float full = nose.position.y - noseRest.y;
            stand.Undo();
            stand.lift = .5f; stand.Apply(.02f);
            float half = nose.position.y - noseRest.y;
            Assert.That(half, Is.GreaterThan(.2f * full).And.LessThan(.8f * full));
        }
    }
}
