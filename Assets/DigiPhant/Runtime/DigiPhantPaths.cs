// StudentWork adaptation: where the Python bridge, its environment, the pose model and recordings live.
// In the Editor that is the project (tracked Tracking/ plus the starter's environment and pose model in
// DigiPhantStarter/Tracking). In a standalone build it is a Tracking/ folder beside the app, which the
// build step fills (StudentWork.Editor.StandaloneBuild), with Recordings/ beside it too.
using System.IO;
using UnityEngine;

namespace DigiPhant
{
    public static class DigiPhantPaths
    {
        static bool Windows => Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer;

        /// The project root in the Editor; in a build, the folder holding the app
        /// (macOS: X.app/Contents is the data path; Windows and Linux: X_Data).
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,
            Application.isEditor ? ".." : Application.platform == RuntimePlatform.OSXPlayer ? "../.." : ".."));

        /// Folder with bridge.py and gesture_recognizer.task.
        public static string Tracking => Path.Combine(Root, "Tracking");

        /// Folder with the Python environment, pose model and encode_recording.py.
        public static string StarterTracking => Application.isEditor ? Path.Combine(Root, "DigiPhantStarter", "Tracking") : Tracking;

        public static string Python => Path.Combine(StarterTracking, Windows ? ".venv/Scripts/python.exe" : ".venv/bin/python");
        public static string PoseModel => Path.Combine(StarterTracking, "pose_landmarker_full.task");
        public static string Recordings => Path.Combine(Root, "Recordings");

        /// What to tell the user when the tracking files are missing.
        public static string SetupHint => Application.isEditor
            ? "follow DigiPhantStarter/README.md section 3 (Tools/restore_starter.sh)"
            : "run setup_tracking.command beside the app";
    }
}
