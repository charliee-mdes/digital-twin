using DigiPhant;
using UnityEngine;

namespace StudentWork.Editor.Tests
{
    /// A minimal animated puppet for locomotion tests: root (controller, locomotion, animator) with one
    /// child bone. "Ramp" clips move the bone's local x from 0 to 1 over one second, so the bone's x is
    /// the clip's sampled phase.
    public sealed class TestRig : System.IDisposable
    {
        public readonly GameObject root;
        public readonly Transform bone, motion;
        public readonly DigiPhantLocomotion locomotion;
        public readonly DigiPhantController controller;

        public TestRig()
        {
            root = new GameObject("Test puppet");
            motion = new GameObject("Motion").transform; motion.SetParent(root.transform, false);
            bone = new GameObject("Bone").transform; bone.SetParent(motion, false);
            root.AddComponent<Animator>();
            controller = root.AddComponent<DigiPhantController>();
            controller.inputMode = InputMode.TestSliders;
            locomotion = root.AddComponent<DigiPhantLocomotion>();
            locomotion.travelRoot = root.transform;
            locomotion.elephantAnimator = root.GetComponent<Animator>();
            locomotion.animationMotionRoot = motion;
            locomotion.followCamera = null;
            locomotion.inputSmoothing = 0;
            locomotion.animationBlendSeconds = .001f;
            locomotion.stageRadius = 0;
            var ramp = Ramp();
            locomotion.idle = Flat();
            locomotion.walk = locomotion.run = locomotion.backward = locomotion.turnLeft = locomotion.turnRight = ramp;
        }

        public static AnimationClip Ramp()
        {
            var clip = new AnimationClip { name = "ramp" };
            clip.SetCurve("Motion/Bone", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Linear(0, 0, 1, 1));
            return clip;
        }
        public static AnimationClip Flat()
        {
            var clip = new AnimationClip { name = "flat" };
            clip.SetCurve("Motion/Bone", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0, 1, 0));
            return clip;
        }

        /// One locomotion step of `dt` seconds (Evaluate clamps dt to 0.1).
        public void Step(float dt = .1f) => locomotion.Evaluate(Time.realtimeSinceStartup, dt);

        /// Calls a Unity message (Start, Update, OnEnable...) directly: edit-mode tests don't get them, and
        /// SendMessage asserts outside Play mode.
        public static void Call(object target, string method)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var m = type.GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly, null, System.Type.EmptyTypes, null);
                if (m != null) { m.Invoke(target, null); return; }
            }
            throw new System.MissingMethodException(target.GetType().Name, method);
        }

        public void Dispose()
        {
            locomotion.StopAnimation();
            Object.DestroyImmediate(root);
        }
    }
}
