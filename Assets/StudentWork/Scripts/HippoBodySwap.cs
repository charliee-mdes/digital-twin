// StudentWork: swaps the elephant for the hippo in the river level, and back again. HippoRiverLevel calls it
// while the screen is faded out. The hippo appears where the elephant stood, facing the same way; locomotion
// switches to the hippo's clips and gait, the eat trigger plays the hippo's mouth-open clip, and the hippo
// yawns and swishes its tail on its own. Going back restores every setting it changed.
// If the hippo model isn't restored (it is licensed and kept out of Git), the elephant stays.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    public class HippoBodySwap
    {
        readonly DigiPhantLocomotion loco;
        readonly LandmarkAction eat;
        GameObject hippo;
        HippoBehaviour behaviour;
        readonly List<GameObject> hidden = new List<GameObject>();
        bool warned;

        // Elephant settings to put back.
        Animator animator;
        Transform motionRoot;
        AnimationClip idle, walk, run, backward, turnLeft, turnRight, walkLeft, walkRight, runLeft, runRight, eatClip;
        float walkClipRate, runClipRate, turnClipRate, walkSpeed, runSpeed, backwardSpeed;
        bool reverseBackwardClip;

        public HippoBodySwap(DigiPhantLocomotion locomotion, LandmarkAction eatTrigger)
        {
            loco = locomotion;
            eat = eatTrigger;
        }

        public bool IsHippo => hippo != null;

        public bool ToHippo()
        {
            if (IsHippo) return true;
            if (loco == null || loco.travelRoot == null) return false;
            if (!HippoModel.TryLoad(out var model, out var clips, out var problem))
            {
                if (!warned) Debug.LogWarning("HippoRiverLevel: keeping the elephant: " + problem + ".");
                warned = true;
                return false;
            }
            Save();
            Transform travel = loco.travelRoot;
            hippo = Object.Instantiate(model, travel);
            hippo.name = "Hippo";
            HippoModel.Fit(hippo.transform);
            var hippoAnimator = hippo.GetComponent<Animator>();
            if (hippoAnimator == null) hippoAnimator = hippo.AddComponent<Animator>(); // Unity null: `??` would not work here.
            hippoAnimator.applyRootMotion = false;
            hippoAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            loco.SetBody(hippoAnimator, hippo.transform.Find("rig.001") ?? hippo.transform);
            HippoModel.ApplyGait(loco, clips);
            if (eat != null) eat.clip = clips["idle"]; // Mouth wide open: a big chomp.

            // Hide the elephant (everything else under the travel root) after SetBody has put it back at rest.
            hidden.Clear();
            for (int i = 0; i < travel.childCount; i++)
            {
                var child = travel.GetChild(i).gameObject;
                if (child == hippo || !child.activeSelf) continue;
                child.SetActive(false);
                hidden.Add(child);
            }

            behaviour = loco.gameObject.AddComponent<HippoBehaviour>();
            HippoModel.ConfigureBehaviour(behaviour, clips, hippo.transform);
            return true;
        }

        public void ToElephant()
        {
            if (!IsHippo) return;
            if (behaviour != null) { behaviour.enabled = false; Kill(behaviour); }
            behaviour = null;
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
            loco.SetBody(animator, motionRoot); // Releases the hippo before it is destroyed.
            Restore();
            Kill(hippo);
            hippo = null;
        }

        void Save()
        {
            animator = loco.elephantAnimator; motionRoot = loco.animationMotionRoot;
            idle = loco.idle; walk = loco.walk; run = loco.run; backward = loco.backward;
            turnLeft = loco.turnLeft; turnRight = loco.turnRight;
            walkLeft = loco.walkLeft; walkRight = loco.walkRight; runLeft = loco.runLeft; runRight = loco.runRight;
            walkClipRate = loco.walkClipRate; runClipRate = loco.runClipRate; turnClipRate = loco.turnClipRate;
            reverseBackwardClip = loco.reverseBackwardClip;
            walkSpeed = loco.walkSpeed; runSpeed = loco.runSpeed; backwardSpeed = loco.backwardSpeed;
            eatClip = eat != null ? eat.clip : null;
        }

        void Restore()
        {
            loco.idle = idle; loco.walk = walk; loco.run = run; loco.backward = backward;
            loco.turnLeft = turnLeft; loco.turnRight = turnRight;
            loco.walkLeft = walkLeft; loco.walkRight = walkRight; loco.runLeft = runLeft; loco.runRight = runRight;
            loco.walkClipRate = walkClipRate; loco.runClipRate = runClipRate; loco.turnClipRate = turnClipRate;
            loco.reverseBackwardClip = reverseBackwardClip;
            loco.walkSpeed = walkSpeed; loco.runSpeed = runSpeed; loco.backwardSpeed = backwardSpeed;
            if (eat != null) eat.clip = eatClip;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
