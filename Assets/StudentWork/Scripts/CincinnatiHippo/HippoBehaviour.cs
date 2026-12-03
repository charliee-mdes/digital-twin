// StudentWork: small "alive" touches for the hippo, layered on DigiPhantLocomotion without touching the
// performers' controls. Standing still for a while plays a big yawn (the model's mouth-open idle) through
// the one-shot action slot; while walking, the tail swishes in time with the stride; now and then the head
// gives a quick shake (the model has no ear bones, so this stands in for an ear flick).
// Rotations are applied in LateUpdate after the animation graph has written the pose, and undone at the start
// of the next frame (Update), before the graph runs again. Relying on the graph to overwrite them is not enough:
// at high frame rates (~300 fps) it can leave a bone untouched between nearly identical samples, so the flicks
// piled up and pulled the whole spine out of shape while the hippo walked.
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace StudentWork
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DigiPhantLocomotion))]
    [DefaultExecutionOrder(50)] // After DigiPhantController.LateUpdate evaluates the pose, before ActionCamera.
    public class HippoBehaviour : MonoBehaviour
    {
        [Tooltip("Mouth-open clip played after standing still.")]
        public AnimationClip yawn;
        [Tooltip("Seconds of standing still before a yawn (random in this range).")]
        public Vector2 yawnDelay = new Vector2(6, 10);
        public Transform[] tailBones = new Transform[0];
        [Tooltip("First body bone below the tail. In this rig the tail is the root of the spine chain, so the swish\n" +
                 "puts this bone back where the animation left it, so the body and head stay still.")]
        public Transform spine;
        public Transform head;
        [Range(0, 45)] public float tailSwayDegrees = 14;
        [Tooltip("Tail swishes per second at walking speed.")]
        [Min(0)] public float tailSwayRate = 1.1f;
        [Range(0, 30)] public float headShakeDegrees = 9;
        [Tooltip("Seconds between head shakes (random in this range).")]
        public Vector2 headShakeEvery = new Vector2(5, 9);

        DigiPhantLocomotion locomotion;
        HippoEscapeGame game;
        float stillFor, nextYawn, nextShake, shakeStart = -10;
        bool initialised;
        readonly List<(Transform bone, Vector3 position, Quaternion rotation)> undo = new List<(Transform, Vector3, Quaternion)>();

        void Awake() => Initialise();

        public void Initialise()
        {
            if (initialised) return;
            initialised = true;
            locomotion = GetComponent<DigiPhantLocomotion>();
            game = GetComponent<HippoEscapeGame>();
            nextYawn = Random.Range(yawnDelay.x, yawnDelay.y);
            nextShake = Random.Range(headShakeEvery.x, headShakeEvery.y);
        }

        /// Counts standing-still time and starts a yawn when it is due.
        public void Tick(float dt)
        {
            bool still = locomotion.AnimationActive && Mathf.Abs(locomotion.CurrentSpeed) < .01f &&
                locomotion.CurrentAction == "Idle" && !locomotion.ActionPlaying && !(game != null && game.Finished);
            if (!still) { stillFor = 0; return; }
            stillFor += dt;
            if (stillFor < nextYawn || yawn == null) return;
            if (locomotion.PlayAction(yawn, "Yawn")) { stillFor = 0; nextYawn = Random.Range(yawnDelay.x, yawnDelay.y); }
        }

        /// Adds the tail swish and head shake on top of the animated pose at time `t`.
        public void ApplyFlicks(float t)
        {
            if (locomotion == null || locomotion.ActionPlaying) return;
            undo.Clear();
            foreach (var bone in tailBones) Remember(bone);
            Remember(spine);
            Remember(head);
            Vector3 up = locomotion.travelRoot != null ? locomotion.travelRoot.up : Vector3.up;
            float pace = Mathf.Clamp01(Mathf.Abs(locomotion.CurrentSpeed) / Mathf.Max(.01f, locomotion.walkSpeed));
            // The tail hangs down, so it swishes like a pendulum: about the hippo's forward axis, through the hip.
            Vector3 forward = locomotion.travelRoot != null ? locomotion.travelRoot.forward : Vector3.forward;
            if (pace > 0) SwishTail(Mathf.Sin(t * tailSwayRate * Mathf.PI * 2) * tailSwayDegrees * pace, forward);
            if (head != null && t >= nextShake) { shakeStart = t; nextShake = t + Random.Range(headShakeEvery.x, headShakeEvery.y); }
            float s = t - shakeStart;
            if (head != null && s < .6f)
                head.rotation = Quaternion.AngleAxis(Mathf.Sin(s * 32) * headShakeDegrees * (1 - s / .6f), up) * head.rotation;
        }

        // Swings the tail about `axis` through the hip, more towards the tip. The hippo's rig chains tail tip -> tail base -> spine
        // -> head, so rotating a tail bone would swing the whole body; the spine is put back afterwards.
        void SwishTail(float degrees, Vector3 axis)
        {
            int count = tailBones.Length;
            if (count == 0) return;
            Vector3 hip = spine != null ? spine.position : tailBones[count - 1] != null ? tailBones[count - 1].position : transform.position;
            Vector3 spinePosition = spine != null ? spine.position : default;
            Quaternion spineRotation = spine != null ? spine.rotation : default;
            var positions = new Vector3[count];
            var rotations = new Quaternion[count];
            float reach = .001f;
            for (int i = 0; i < count; i++) if (tailBones[i] != null) reach = Mathf.Max(reach, Vector3.Distance(tailBones[i].position, hip));
            for (int i = 0; i < count; i++)
            {
                if (tailBones[i] == null) continue;
                Vector3 p = tailBones[i].position;
                var turn = Quaternion.AngleAxis(degrees * Mathf.Lerp(.4f, 1, Vector3.Distance(p, hip) / reach), axis);
                positions[i] = hip + turn * (p - hip);
                rotations[i] = turn * tailBones[i].rotation;
            }
            // Parents first, so setting a child is not undone by moving its parent afterwards.
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            System.Array.Sort(order, (a, b) => Depth(tailBones[a]).CompareTo(Depth(tailBones[b])));
            foreach (int i in order) if (tailBones[i] != null) tailBones[i].SetPositionAndRotation(positions[i], rotations[i]);
            if (spine != null) spine.SetPositionAndRotation(spinePosition, spineRotation);
        }

        static int Depth(Transform t) { int d = 0; for (; t != null; t = t.parent) d++; return d; }

        void Remember(Transform bone) { if (bone != null) undo.Add((bone, bone.localPosition, bone.localRotation)); }

        /// Puts the bones back as the animation left them before the last ApplyFlicks.
        public void UndoFlicks()
        {
            foreach (var (bone, position, rotation) in undo)
                if (bone != null) bone.SetLocalPositionAndRotation(position, rotation);
            undo.Clear();
        }

        void Update() { UndoFlicks(); Tick(Time.deltaTime); }
        void LateUpdate() => ApplyFlicks(Time.time);
    }
}
