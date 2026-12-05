using System.Linq;
using DigiPhant;
using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class ThreePersonRolesTests
    {
        TestRig rig;
        ThreePersonRoles roles;

        [SetUp]
        public void Build()
        {
            rig = new TestRig();
            BoneControl Control(string label) => new BoneControl
            {
                label = label, bones = new[] { new GameObject(label).transform }, localAxis = Vector3.up, degrees = 30,
            };
            rig.controller.controls = new[] { Control("Trunk curl"), Control("Left ear"), Control("Right ear"), Control("Tail sway") };
            rig.locomotion.steering = new MovementDriver { sources = new[] { new MovementSource { performer = 1, movement = Movement.Lean, weight = -1 } } };
            roles = rig.root.AddComponent<ThreePersonRoles>();
            TestRig.Call(roles, "Awake");
        }

        [TearDown] public void Destroy() => rig.Dispose();

        void Group(int count)
        {
            rig.controller.performerCount = count;
            TestRig.Call(roles, "Update");
        }

        [Test]
        public void TwoPeopleThumbsSpeedHeadSteers()
        {
            Group(2);
            var speed = rig.locomotion.forward.sources.Single();
            Assert.AreEqual((1, Movement.ThumbsGesture), (speed.performer, speed.movement), "P1 thumbs: one walks, two run");
            Assert.AreEqual(1, rig.locomotion.forward.sensitivity, "one thumbs up (0.5) must stay below the run threshold");
            var steer = rig.locomotion.steering.sources.Single();
            Assert.AreEqual((2, Movement.HeadShift), (steer.performer, steer.movement), "P2 steers with the head");
            Assert.AreEqual(-1, steer.weight, "the head turns the animal the way leaning did");
            CollectionAssert.IsEmpty(rig.controller.controls, "no body-part controls with two");
        }

        [Test]
        public void ThreePeopleRaiseEitherHandToStandUp()
        {
            Group(3);
            Assert.AreEqual(Movement.ThumbsGesture, rig.locomotion.forward.sources.Single().movement);
            Assert.AreEqual((2, Movement.HeadShift),
                (rig.locomotion.steering.sources.Single().performer, rig.locomotion.steering.sources.Single().movement));
            var controls = rig.controller.controls;
            CollectionAssert.AreEquivalent(new[] { Movement.LeftHandHeight, Movement.RightHandHeight }, controls.Select(c => c.movement));
            foreach (var hand in controls)
            {
                Assert.AreEqual((3, false), (hand.performer, hand.absolute), hand.label);
                CollectionAssert.IsEmpty(hand.bones, "only measured: StandUp moves the body");
            }
        }

        [Test]
        public void StandUpFollowsTheHigherHand()
        {
            var stand = rig.root.GetComponent<StandUp>();
            Assert.IsNotNull(stand, "added with the roles");
            Group(3);
            var controls = rig.controller.controls;
            controls[0].current = .2f; controls[1].current = .7f;
            TestRig.Call(roles, "Update");
            Assert.AreEqual(.7f, stand.lift, 1e-5f);
            controls[0].current = -.5f; controls[1].current = -.3f;
            TestRig.Call(roles, "Update");
            Assert.AreEqual(0, stand.lift, "a hand below neutral doesn't push the animal down");
            controls[1].current = 1;
            Group(2);
            Assert.AreEqual(0, stand.lift, "no stand role with two people");
        }

        [Test]
        public void InvertFlipsHeadSteering()
        {
            roles.invertHeadSteering = true;
            Group(2);
            Assert.AreEqual(1, rig.locomotion.steering.sources.Single().weight);
        }

        [Test]
        public void OtherGroupSizesGetTheSceneControlsBack()
        {
            var sceneSteering = rig.locomotion.steering;
            Group(3);
            Group(1);
            Assert.AreSame(sceneSteering, rig.locomotion.steering);
            Assert.AreEqual(4, rig.controller.controls.Length);
        }
    }
}
