// StudentWork: makes a playable macOS app. DigiPhant → Student → Build Mac App (or batch mode:
// -executeMethod StudentWork.Editor.StandaloneBuild.BuildMac) writes Builds/DigiPhant/:
//   DigiPhant.app             the two performance scenes (team scene first)
//   Tracking/                 bridge.py, encoder, MediaPipe models and a Python environment (.venv)
//   setup_tracking.command    (re)creates Tracking/.venv on another Mac; needs Python 3.14 from python.org
//   Recordings/               created by Record performance
// Before any build it refreshes Resources/StudentWorkBuildAssets.asset (hippo model, trumpet, runtime shaders),
// which a build needs because the Editor loads those by path. The hippo model must be restored first.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StudentWork.Editor
{
    public class StandaloneBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        const string AssetPath = "Assets/StudentWork/Resources/" + StudentWorkBuildAssets.ResourceName + ".asset";
        const string OutputFolder = "Builds/DigiPhant";
        const string AppName = "DigiPhant.app";
        const string CameraReason = "DigiPhant tracks the performers' poses and gestures with the webcam to drive the elephant.";
        static readonly string[] RuntimeShaders = { "StudentWork/Text3D", "Universal Render Pipeline/Lit" };

        public int callbackOrder => 0;

        [MenuItem("DigiPhant/Student/Build Mac App")]
        static void BuildMacMenu() => BuildMac();

        /// Builds Builds/DigiPhant/DigiPhant.app. Exits with an error code in batch mode if the build fails.
        public static void BuildMac()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputFolder, AppName),
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log($"STANDALONE_BUILD {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB, {string.Join(", ", scenes)}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            WriteBuildAssets();
        }

        /// Fills Resources/StudentWorkBuildAssets.asset from the restored hippo model, the elephant's trumpet and
        /// the shaders only found by name. Missing pieces are logged; the rest of the game still builds.
        public static StudentWorkBuildAssets WriteBuildAssets()
        {
            var assets = AssetDatabase.LoadAssetAtPath<StudentWorkBuildAssets>(AssetPath);
            if (assets == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                assets = ScriptableObject.CreateInstance<StudentWorkBuildAssets>();
                AssetDatabase.CreateAsset(assets, AssetPath);
            }
            assets.hippoModel = AssetDatabase.LoadAssetAtPath<GameObject>(HippoModel.ModelPath);
            assets.hippoClips = HippoModel.LoadClips(HippoModel.ModelPath).Values.ToArray();
            assets.trumpet = AssetDatabase.LoadAllAssetsAtPath(FionaMemorialVisit.TrumpetPath).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            assets.shaders = RuntimeShaders.Select(Shader.Find).Where(s => s != null).ToArray();
            if (assets.hippoModel == null) Debug.LogWarning("Build: hippo model not restored, so the build has no hippo (Tools/restore_starter.sh).");
            if (assets.trumpet == null) Debug.LogWarning("Build: elephant trumpet clip missing at " + FionaMemorialVisit.TrumpetPath);
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
            return assets;
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneOSX) return;
            string app = Path.GetFullPath(report.summary.outputPath), root = Path.GetDirectoryName(app);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // macOS asks for camera access on the app's behalf (the bridge it starts inherits it), and only shows the
            // prompt if the app says why. Changing Info.plist breaks the build's signature, so sign it again (ad hoc).
            Run("/usr/bin/plutil", $"-replace NSCameraUsageDescription -string \"{CameraReason}\" \"{app}/Contents/Info.plist\"");
            Run("/usr/bin/codesign", $"--force --deep --sign - \"{app}\"");
            string tracking = Path.Combine(root, "Tracking");
            Directory.CreateDirectory(tracking);
            Copy(Path.Combine(project, "Tracking"), tracking, "bridge.py", "gesture_recognizer.task", "requirements.txt");
            Copy(Path.Combine(project, "DigiPhantStarter", "Tracking"), tracking, "pose_landmarker_full.task", "encode_recording.py");
            string setup = Path.Combine(root, "setup_tracking.command");
            File.WriteAllText(setup, SetupScript);
            Run("/bin/chmod", $"+x \"{setup}\"");
            // Creates Tracking/.venv now, so the app runs as built on this Mac.
            if (Run("/bin/zsh", $"-l \"{setup}\"") != 0)
                Debug.LogWarning("Build: Tracking/.venv was not created. Run setup_tracking.command beside the app.");
            File.WriteAllText(Path.Combine(root, "HOW TO PLAY.txt"), HowToPlay);
            // Unity's debug symbols: kept out of what gets shared.
            string symbols = Path.Combine(root, Path.GetFileNameWithoutExtension(app) + "_BackUpThisFolder_ButDontShipItWithYourGame");
            if (Directory.Exists(symbols)) Directory.Delete(symbols, true);
            Debug.Log("STANDALONE_BUILD tracking folder ready: " + tracking);
        }

        static void Copy(string from, string to, params string[] names)
        {
            foreach (var name in names)
            {
                string source = Path.Combine(from, name);
                if (File.Exists(source)) File.Copy(source, Path.Combine(to, name), true);
                else Debug.LogWarning("Build: missing " + source + " (run Tools/restore_starter.sh).");
            }
        }

        static int Run(string file, string args)
        {
            using var process = Process.Start(new ProcessStartInfo(file, args)
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) Debug.LogWarning($"Build: {Path.GetFileName(file)} {args} failed:\n{output}");
            return process.ExitCode;
        }

        const string HowToPlay = @"DigiPhant (Team Fiona: Charlie Eshleman, Navya Batra, Jordan Panzier)
A Mac app (Apple Silicon). Keep DigiPhant.app, Tracking/ and setup_tracking.command together in this folder.

1. Install Python 3.14 from https://www.python.org/downloads/ (once per Mac).
2. Double-click setup_tracking.command. It sets up the camera tracking (MediaPipe, OpenCV) in Tracking/.venv.
   It needs an internet connection the first time. If macOS blocks it, right-click it and choose Open.
3. Open DigiPhant.app. If macOS says it can't be verified, right-click it and choose Open.
   Allow camera access when asked.
4. Choose the group size, select Camera, stand in frame (one strip per person with three), and click
   Set neutral pose. Hold still through the 10-second countdown.
5. P1: one thumbs up walks, two run, thumbs down backs up. P2: move your head side to side to steer.
   P3: raise a hand to rear the animal up. Face the water basin to drink and go to the river; face the
   bush there to come back; face the Fiona memorial past the finish arch to open the Cincinnati escape.

Without a camera, choose Test sliders. Recordings are saved to Recordings/ next to the app.
Quit with Cmd+Q.
";

        const string SetupScript = @"#!/bin/zsh
# Sets up the camera tracking for DigiPhant.app: a Python environment in Tracking/.venv with MediaPipe and
# OpenCV. Needs Python 3.14 (python.org installer, or set PYTHON=/path/to/python3.14). Safe to re-run.
cd ""$(dirname ""$0"")""
PY=""${PYTHON:-python3.14}""
if Tracking/.venv/bin/python -c 'import mediapipe, cv2' 2>/dev/null; then
  echo 'Tracking is already set up.'; exit 0
fi
if ! command -v ""$PY"" >/dev/null; then
  echo 'Python 3.14 not found. Install it from https://www.python.org/downloads/ and run this again.'; exit 1
fi
rm -rf Tracking/.venv
""$PY"" -m venv Tracking/.venv || exit 1
Tracking/.venv/bin/python -m pip install -q --upgrade pip
Tracking/.venv/bin/python -m pip install -q -r Tracking/requirements.txt || exit 1
echo 'Tracking is set up. Open DigiPhant.app.'
";
    }
}
