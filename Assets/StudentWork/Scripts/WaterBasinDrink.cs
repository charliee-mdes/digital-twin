// StudentWork: when the elephant walks up to the Savannah water basin and faces it,
// it stops and plays the drink animation (see LandmarkAction for how the trigger works).
namespace StudentWork
{
    [UnityEngine.DisallowMultipleComponent]
    public class WaterBasinDrink : LandmarkAction
    {
        protected override string DefaultLandmarkName => "Water basin";
        protected override string ActionLabel => "Drinking";
    }
}
