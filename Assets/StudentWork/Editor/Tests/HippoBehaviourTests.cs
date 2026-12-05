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
        public void FlicksDoNotPileUpWhenTheGraphLeavesABoneAlone()
        {
            // The test clips don't animate the tail: like a high-frame-rate frame where the gait graph leaves a bone
            // untouched. Each frame's swish must be undone before the next, or it piles up (the distorted-hippo bug).
            Quaternion rest = tail.localRotation;
            rig.locomotion.testForward = .5f;
            for (int frame = 0; frame < 200; frame++)
            {
                behaviour.UndoFlicks();
                rig.Step(.003f);
                Assert.That(Quaternion.Angle(rest, tail.localRotation), Is.LessThan(.01f), "frame " + frame + ": last swish undone");
                behaviour.ApplyFlicks(1.3f + frame * .003f);
            }
            Assert.That(Quaternion.Angle(rest, tail.localRotation), Is.GreaterThan(1f), "the tail does swish");
        }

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
        public void TailSwayDoesNotMoveTheBody()
        {
            // The hippo's rig chains tail tip -> tail base -> spine -> head (the tail is the chain's root).
            var tip = new GameObject("Tail tip").transform; tip.SetParent(rig.motion, false); tip.localPosition = new Vector3(0, .3f, -2.2f);
            var tailBase = new GameObject("Tail base").transform; tailBase.SetParent(tip, false); tailBase.localPosition = new Vector3(0, .6f, .2f);
            var spine = new GameObject("Spine").transform; spine.SetParent(tailBase, false); spine.localPosition = new Vector3(0, .1f, .1f);
            var head = new GameObject("Head").transform; head.SetParent(spine, false); head.localPosition = new Vector3(0, .2f, 4f);
            behaviour.tailBones = new[] { tip, tailBase };
            behaviour.spine = spine;
            behaviour.head = null;
            behaviour.tailSwayDegrees = 30;
            rig.locomotion.testForward = .5f;
            rig.Step();
            Vector3 headBefore = head.position, tipBefore = tip.position;
            Quaternion headRotation = head.rotation;
            behaviour.ApplyFlicks(1.3f);
            Assert.That(Vector3.Distance(headBefore, head.position), Is.LessThan(1e-4f), "head must not swing with the tail");
            Assert.That(Quaternion.Angle(headRotation, head.rotation), Is.LessThan(.01f));
            Assert.That(Mathf.Abs(tip.position.x - tipBefore.x), Is.GreaterThan(.05f), "tail tip should swish sideways");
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
