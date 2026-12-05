using DigiPhant;
using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class HippoBodySwapTests
    {
        // A body under the travel root, as in the scenes: Body/Motion/Bone (the TestRig clips animate Motion/Bone).
        static (Animator animator, Transform motion, Transform bone) Body(TestRig rig, string name)
        {
            var body = new GameObject(name);
            body.transform.SetParent(rig.root.transform, false);
            var motion = new GameObject("Motion").transform; motion.SetParent(body.transform, false);
            var bone = new GameObject("Bone").transform; bone.SetParent(motion, false);
            return (body.AddComponent<Animator>(), motion, bone);
        }

        [Test]
        public void SetBodyKeepsTravelAndDrivesTheNewBody()
        {
            using var rig = new TestRig();
            var first = Body(rig, "First body");
            rig.locomotion.SetBody(first.animator, first.motion);
            rig.locomotion.testForward = 1;
            rig.Step(); rig.Step();
            Vector3 travelled = rig.root.transform.position;
            Assert.Greater(travelled.z, 0, "puppet should have walked");
            Assert.Greater(first.bone.localPosition.x, 0, "first body animated");

            var other = Body(rig, "Other body");
            var (animator, motion, bone) = other;
            rig.locomotion.SetBody(animator, motion);
            Assert.AreEqual(0, first.bone.localPosition.x, 1e-4f, "old body back at rest");
            Assert.AreEqual(travelled, rig.root.transform.position, "travel root kept");

            rig.locomotion.testForward = 1; // SetBody stops motion, which zeroes the test sliders.
            rig.Step(.05f);
            Assert.IsTrue(rig.locomotion.AnimationActive);
            Assert.Greater(bone.localPosition.x, 0, "the ramp clip now animates the new body's bone");
            Assert.Greater(rig.root.transform.position.z, travelled.z, "still travelling");
        }

        [Test]
        public void SwapsToHippoAndBack()
        {
            if (!System.IO.File.Exists(HippoModel.ModelPath)) Assert.Ignore("Hippo model not restored.");
            using var rig = new TestRig();
            var eat = rig.root.AddComponent<FeedingBushEat>();
            var eatClip = eat.clip = TestRig.Flat();
            var elephantWalk = rig.locomotion.walk;
            var elephantAnimator = rig.locomotion.elephantAnimator;
            float elephantSpeed = rig.locomotion.walkSpeed;
            rig.root.transform.SetPositionAndRotation(new Vector3(3, 0, 4), Quaternion.Euler(0, 90, 0));
            rig.Step();

            var swap = new HippoBodySwap(rig.locomotion, eat);
            Assert.IsTrue(swap.ToHippo());
            var hippo = rig.root.transform.Find("Hippo");
            Assert.IsNotNull(hippo);
            Assert.AreSame(hippo.GetComponent<Animator>(), rig.locomotion.elephantAnimator);
            Assert.AreEqual("walk", rig.locomotion.walk.name);
            Assert.AreEqual("idle2", rig.locomotion.idle.name);
            Assert.IsTrue(rig.locomotion.reverseBackwardClip);
            Assert.AreEqual("idle", eat.clip.name, "eating plays the hippo's chomp");
            Assert.IsFalse(rig.motion.gameObject.activeSelf, "elephant hidden");
            Assert.IsNotNull(rig.root.GetComponent<HippoBehaviour>());
            Assert.AreEqual(new Vector3(3, 0, 4), rig.root.transform.position, "hippo appears where the elephant stood");
            // The travel root faces sideways (+x): the hippo must still be fitted along its own length.
            var fitted = HippoModel.BakedBounds(hippo);
            Assert.That(fitted.size.z, Is.EqualTo(HippoModel.Length).Within(.3f), "nose-to-tail along the heading");
            Assert.Less(fitted.size.x, fitted.size.z, "narrower than long");
            Assert.That(fitted.min.y, Is.EqualTo(0).Within(.05f), "standing on the ground");
            Assert.That(fitted.center.x, Is.EqualTo(0).Within(.05f), "centred on the travel root");
            rig.Step();
            Assert.IsTrue(rig.locomotion.AnimationActive, "gait graph runs on the hippo");

            swap.ToElephant();
            Assert.IsNull(rig.root.transform.Find("Hippo"));
            Assert.IsTrue(rig.motion.gameObject.activeSelf, "elephant shown");
            Assert.AreSame(elephantAnimator, rig.locomotion.elephantAnimator);
            Assert.AreSame(elephantWalk, rig.locomotion.walk);
            Assert.IsFalse(rig.locomotion.reverseBackwardClip);
            Assert.AreEqual(elephantSpeed, rig.locomotion.walkSpeed);
            Assert.AreSame(eatClip, eat.clip);
            Assert.IsNull(rig.root.GetComponent<HippoBehaviour>());
            rig.Step();
            Assert.IsTrue(rig.locomotion.AnimationActive, "gait graph runs on the elephant again");
        }
    }
}
