// StudentWork: small "alive" touches for the hippo, layered on DigiPhantLocomotion without touching the
// performers' controls. Standing still for a while plays a big yawn (the model's mouth-open idle) through
// the one-shot action slot; while walking, the tail swishes in time with the stride; now and then the head
// gives a quick shake (the model has no ear bones, so this stands in for an ear flick).
// Rotations are applied in LateUpdate after the animation graph has written the pose, so they never
// accumulate: the graph rewrites those bones every frame.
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
            Vector3 up = locomotion.travelRoot != null ? locomotion.travelRoot.up : Vector3.up;
            float pace = Mathf.Clamp01(Mathf.Abs(locomotion.CurrentSpeed) / Mathf.Max(.01f, locomotion.walkSpeed));
            if (pace > 0)
            {
                float swing = Mathf.Sin(t * tailSwayRate * Mathf.PI * 2) * tailSwayDegrees * pace;
                for (int i = 0; i < tailBones.Length; i++)
                    if (tailBones[i] != null)
                        tailBones[i].rotation = Quaternion.AngleAxis(swing * (1 + i * .35f) / tailBones.Length * 2, up) * tailBones[i].rotation;
            }
            if (head != null && t >= nextShake) { shakeStart = t; nextShake = t + Random.Range(headShakeEvery.x, headShakeEvery.y); }
            float s = t - shakeStart;
            if (head != null && s < .6f)
                head.rotation = Quaternion.AngleAxis(Mathf.Sin(s * 32) * headShakeDegrees * (1 - s / .6f), up) * head.rotation;
        }

        void Update() => Tick(Time.deltaTime);
        void LateUpdate() => ApplyFlicks(Time.time);
    }
}
