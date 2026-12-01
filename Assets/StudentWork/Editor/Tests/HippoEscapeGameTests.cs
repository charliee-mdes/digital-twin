using NUnit.Framework;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    public class HippoEscapeGameTests
    {
        TestRig rig;
        CincinnatiCourse course;
        HippoGoal gate, fountain, river;
        HippoEscapeGame game;

        [SetUp]
        public void Build()
        {
            course = new GameObject("Course").AddComponent<CincinnatiCourse>();
            course.Build();
            rig = new TestRig();
            rig.root.transform.SetPositionAndRotation(course.StartPosition, course.StartRotation);
            HippoGoal Goal(string landmark, string label, bool finish)
            {
                var g = rig.root.AddComponent<HippoGoal>();
                g.landmarkName = landmark; g.goalLabel = label; g.isFinish = finish; g.clip = TestRig.Ramp();
                return g;
            }
            gate = Goal(CincinnatiCourse.Gate, "Break out of the zoo", false);
            fountain = Goal(CincinnatiCourse.Fountain, "Splash in the fountain", false);
            river = Goal(CincinnatiCourse.RiverRailing, "Reach the river", true);
            game = rig.root.AddComponent<HippoEscapeGame>();
            game.Initialise();
        }

        [TearDown]
        public void Destroy() { rig.Dispose(); course.Clear(); Object.DestroyImmediate(course.gameObject); }

        [Test]
        public void GoalTicksOnAction()
        {
            Vector3 basin = course.Landmark(CincinnatiCourse.Fountain).position;
            rig.root.transform.SetPositionAndRotation(new Vector3(basin.x, 0, basin.z - 3.6f), Quaternion.identity);
            rig.Step(); // Starts the animation graph.
            TestRig.Call(fountain, "Start");
            TestRig.Call(fountain, "Update");
            Assert.IsTrue(game.IsDone(fountain));
            Assert.IsFalse(game.IsDone(gate));
            Assert.IsTrue(rig.locomotion.ActionPlaying, "reaction should play");
        }

        [Test]
        public void FinishWithoutOtherGoals()
        {
            game.MarkReached(river);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.IsDone(gate));
        }

        [Test]
        public void TimerStartsOnFirstMove()
        {
            game.Tick(1);
            Assert.AreEqual(0, game.ElapsedSeconds);
            rig.locomotion.testForward = 1;
            rig.Step();
            game.Tick(1);
            Assert.AreEqual(1, game.ElapsedSeconds, 1e-4);
        }

        [Test]
        public void TimerStopsAtFinish()
        {
            rig.locomotion.testForward = 1;
            rig.Step();
            game.Tick(2);
            game.MarkReached(river);
            game.Tick(5);
            Assert.AreEqual(2, game.ElapsedSeconds, 1e-4);
            Assert.AreEqual("0:02", HippoEscapeGame.FormatTime(game.ElapsedSeconds));
        }

        [Test]
        public void RestartClearsState()
        {
            rig.locomotion.testForward = 1;
            rig.Step();
            rig.locomotion.PlayAction(TestRig.Ramp(), "Roar");
            game.Tick(3);
            game.MarkReached(gate);
            game.MarkReached(river);
            game.Restart();
            Assert.IsFalse(game.Finished);
            Assert.IsFalse(game.IsDone(gate));
            Assert.AreEqual(0, game.ElapsedSeconds);
            Assert.IsFalse(rig.locomotion.ActionPlaying);
            Assert.AreEqual(course.StartPosition, rig.root.transform.position);
        }

        [Test]
        public void RestartKeepsCalibration()
        {
            TestRig.Call(rig.controller, "OnEnable"); // Allocates tracking buffers (edit mode skips OnEnable).
            rig.locomotion.enableLocomotion = false; // No camera inputs to see in a test.
            rig.controller.Calibrate();
            rig.locomotion.enableLocomotion = true;
            Assert.IsTrue(rig.controller.IsCalibrated);
            game.Restart();
            Assert.IsTrue(rig.controller.IsCalibrated, "performers should not have to recalibrate after Restart");
        }

        [Test]
        public void FormatsMinutesAndSeconds()
        {
            Assert.AreEqual("1:05", HippoEscapeGame.FormatTime(65.4f));
        }
    }
}
