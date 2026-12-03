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
            rig.controller.controls = new[] { Control("Trunk curl"), Control("Left ear"), Control("Right ear") };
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
        public void ThreePeopleAddArmFlapsForTheEars()
        {
            Group(3);
            Assert.AreEqual(Movement.ThumbsGesture, rig.locomotion.forward.sources.Single().movement);
            Assert.AreEqual((2, Movement.HeadShift),
                (rig.locomotion.steering.sources.Single().performer, rig.locomotion.steering.sources.Single().movement));
            var controls = rig.controller.controls;
            CollectionAssert.AreEquivalent(new[] { "Left ear (P3 arm flaps)", "Right ear (P3 arm flaps)" }, controls.Select(c => c.label));
            foreach (var ear in controls)
                Assert.AreEqual((3, Movement.ArmSpread, false), (ear.performer, ear.movement, ear.absolute), ear.label);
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
            Assert.AreEqual(3, rig.controller.controls.Length);
        }
    }
}
