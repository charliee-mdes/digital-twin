using NUnit.Framework;

namespace StudentWork.Editor.Tests
{
    public class LocomotionClipRateTests
    {
        TestRig rig;
        [SetUp] public void Build() => rig = new TestRig();
        [TearDown] public void Destroy() => rig.Dispose();

        [Test]
        public void DefaultsPlayBackwardClipForwards()
        {
            rig.locomotion.testForward = -1;
            rig.Step();
            Assert.That(rig.bone.localPosition.x, Is.EqualTo(.1f).Within(.01f));
        }

        [Test]
        public void ReverseBackwardSamplesClipBackwards()
        {
            rig.locomotion.reverseBackwardClip = true;
            rig.locomotion.testForward = -1;
            rig.Step();
            Assert.That(rig.bone.localPosition.x, Is.EqualTo(.9f).Within(.01f));
        }

        [Test]
        public void RunClipRateSpeedsCycle()
        {
            rig.locomotion.runClipRate = 1.7f;
            rig.locomotion.testForward = 1;
            rig.Step();
            Assert.AreEqual("Run", rig.locomotion.CurrentAction);
            Assert.That(rig.bone.localPosition.x, Is.EqualTo(.17f).Within(.01f));
        }

        [Test]
        public void WalkClipRateSpeedsWalkAndBackward()
        {
            rig.locomotion.walkClipRate = 2;
            rig.locomotion.testForward = -1;
            rig.Step();
            Assert.That(rig.bone.localPosition.x, Is.EqualTo(.2f).Within(.01f), "backward shares the walk rate");
        }

        [Test]
        public void TurnClipRateSlowsCycle()
        {
            rig.locomotion.turnClipRate = .5f;
            rig.locomotion.testSteering = 1;
            rig.Step();
            Assert.AreEqual("Turn right", rig.locomotion.CurrentAction);
            // Turn rate at full steer: 60 deg/s / 18.75 = 3.2 cycles-per-clip-length; 0.1 s * 3.2 * 0.5.
            Assert.That(rig.bone.localPosition.x, Is.EqualTo(.16f).Within(.01f));
        }

        [Test]
        public void ConstrainTravelIsApplied()
        {
            rig.locomotion.constrainTravel = (from, to) => new UnityEngine.Vector3(from.x, to.y, System.Math.Min(to.z, .05f));
            rig.locomotion.testForward = 1;
            for (int i = 0; i < 5; i++) rig.Step();
            Assert.That(rig.root.transform.position.z, Is.EqualTo(.05f).Within(.001f));
        }
    }
}
