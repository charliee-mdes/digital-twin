# Notes for Claude / coding agents

Read [README.md](README.md) first. It is the setup and run guide for this repository.

## Getting a teammate running (macOS)

1. Check the prerequisites: Unity 6000.6.10f1 at `/Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app`,
   and `python3.14` on PATH. If either is missing, tell the user what to install. Don't substitute
   another Unity or Python version.
2. Run `Tools/restore_starter.sh` from the repo root. It is idempotent and never overwrites existing files.
   It must end with `[6/6] Bridge tests passed.`
3. Launch with `Tools/open_unity_mac.command`, **never** `open -a Unity`/Unity Hub without
   `-projectPath`, and never through Unity Hub. Launching directly is what lets macOS grant camera
   access to Unity, and through it to the Python bridge.
4. Camera permission is a GUI step only the user can do: ask them to run
   **DigiPhant → Student → Request Camera Permission For Unity** (Play stopped) and click Allow.
   If it was denied before: `tccutil reset Camera com.unity3d.UnityEditor5.x`, quit Unity, relaunch with
   the script, and ask again.
5. Scenes: `Assets/StudentWork/Scenes/DigiPhant_Team.unity` (main) and `CincinnatiHippo.unity` (tracked; needs the hippo
   model restored before Unity first opens). Press Play; the bridge starts automatically.

## Rules

- Never start a second Unity editor on the same project. The launch script checks for this; respect it.
- Don't commit `Assets/Elephant`, `DigiPhantStarter/`, `*.task` models, `.venv`, recordings or
  Unity-generated folders. `.gitignore` already covers them.
- New scripts and scenes go in `Assets/StudentWork/`. `Assets/DigiPhant/` holds adapted starter code;
  keep its `.meta` GUIDs intact.
- Work on a feature branch and ask before merging or pushing to `main`.
- Bridge tests: `(cd Tracking && ../DigiPhantStarter/Tracking/.venv/bin/python -m unittest test_bridge test_gestures)`.
- You can't verify camera, Play mode or the Game view headlessly. Report those as checks for the user
  to do, not as passed.
