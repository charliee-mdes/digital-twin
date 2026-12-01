using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class HippoBehaviourTests
    {
        TestRig rig;
        HippoBehaviour behaviour;
        Transform tail;

        [SetUp]
        public void Build()
        {
            rig = new TestRig();
            tail = new GameObject("Tail").transform;
            tail.SetParent(rig.motion, false);
            behaviour = rig.root.AddComponent<HippoBehaviour>();
            behaviour.yawn = TestRig.Ramp();
            behaviour.yawnDelay = new Vector2(1, 1);
            behaviour.tailBones = new[] { tail };
            behaviour.Initialise();
            rig.Step();
        }

        [TearDown] public void Destroy() => rig.Dispose();

        [Test]
        public void YawnsAfterStandingStill()
        {
            behaviour.Tick(.6f);
            Assert.IsFalse(rig.locomotion.ActionPlaying, "too early");
            behaviour.Tick(.6f);
            Assert.IsTrue(rig.locomotion.ActionPlaying);
            rig.Step();
            Assert.AreEqual("Yawn", rig.locomotion.CurrentAction);
        }

        [Test]
        public void NoYawnWhileMoving()
        {
            rig.locomotion.testForward = 1;
            rig.Step();
            behaviour.Tick(5);
            Assert.IsFalse(rig.locomotion.ActionPlaying);
        }

        [Test]
        public void NoYawnDuringAnotherReaction()
        {
            var roar = TestRig.Ramp();
            rig.locomotion.PlayAction(roar, "Roar");
            behaviour.Tick(5);
            rig.Step();
            Assert.AreEqual("Roar", rig.locomotion.CurrentAction);
        }

        [Test]
        public void StandingStillAgainRestartsTheWait()
        {
            behaviour.Tick(.9f);
            rig.locomotion.testForward = 1; rig.Step(); behaviour.Tick(.1f);
            rig.locomotion.testForward = 0; rig.Step(); behaviour.Tick(.5f);
            Assert.IsFalse(rig.locomotion.ActionPlaying, "moving should reset the yawn timer");
        }

        [Test]
        public void TailSwaysOnlyWhileWalking()
        {
            Quaternion rest = tail.rotation;
            behaviour.ApplyFlicks(1.3f);
            Assert.That(Quaternion.Angle(rest, tail.rotation), Is.LessThan(.01f), "still hippo: no sway");
            rig.locomotion.testForward = .5f;
            rig.Step();
            tail.rotation = rest;
            behaviour.ApplyFlicks(1.3f);
            Assert.That(Quaternion.Angle(rest, tail.rotation), Is.GreaterThan(1f));
        }
    }
}
