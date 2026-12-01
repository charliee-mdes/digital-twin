// StudentWork: one goal of the Cincinnati Hippo escape. When the hippo walks up to the goal's landmark
// in the Cincinnati course and faces it, its reaction clip plays (with the side-on ActionCamera shot)
// and HippoEscapeGame ticks the goal off.
using UnityEngine;

namespace StudentWork
{
    public class HippoGoal : LandmarkAction
    {
        [Tooltip("Checklist text, e.g. \"Reach the river\".")]
        public string goalLabel;
        [Tooltip("Shown briefly when the goal is reached the first time.")]
        public string toast;
        [Tooltip("Reaching this goal ends the escape.")]
        public bool isFinish;
        [Tooltip("Shown as the hippo's action while the reaction plays.")]
        public string reactionLabel = "Roar";

        protected override string ActionLabel => reactionLabel;
        protected override string DefaultLandmarkName => landmarkName;

        protected override Transform FindLandmark()
        {
            var course = FindFirstObjectByType<CincinnatiCourse>();
            return course != null ? course.Landmark(landmarkName) : null;
        }
    }
}
