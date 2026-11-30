// StudentWork: when the elephant walks up to the feeding bush and faces it, it stops and
// plays the eat animation (see LandmarkAction for how the trigger works). HippoRiverLevel
// enables it in the river level and points it at that level's copy of the bush.
namespace StudentWork
{
    [UnityEngine.DisallowMultipleComponent]
    public class FeedingBushEat : LandmarkAction
    {
        protected override string DefaultLandmarkName => "Feeding bush";
        protected override string ActionLabel => "Eating";
    }
}
