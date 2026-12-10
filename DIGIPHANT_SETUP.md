# DIGIPHANT_SETUP: tested setup, mappings and limitations

The setup record for this project, as asked for in the instructor starter's `AGENT_SETUP.md` and
`STUDENT_GIT.md`. [README.md](README.md) is the step-by-step quick start; this file records what was
actually used and tested.

## Environment used

| Item | Value |
| --- | --- |
| OS | macOS 26.6.2, Apple Silicon (arm64) |
| Unity editor | 6000.6.10f1 (revision 40e81493c67d) |
| Render pipeline | Universal Render Pipeline 17.6.0 (`Assets/Settings/PC_RPAsset.asset`) |
| Other packages | Input System 1.20.1, Test Framework 1.8.0. Full list in `Packages/manifest.json` and `packages-lock.json` |
| Python | 3.14.7 |
| Python packages | mediapipe 0.10.35, opencv-contrib-python 4.14.0.94 (pinned in [`Tracking/requirements.txt`](Tracking/requirements.txt)); numpy 2.5.5 comes with them |
| Python environment | `DigiPhantStarter/Tracking/.venv` (created by `Tools/restore_starter.sh`) |

## Starter and omitted assets

| What | Where it comes from | Where it goes |
| --- | --- | --- |
| Instructor starter | `https://github.com/kommanderpi/studentstarter.git` @ `4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f` | `DigiPhantStarter/` (ignored) |
| Elephant model and textures | `DigiPhantStarter/Elephant` + `Elephant.meta`, copied with their original `.meta` files | `Assets/Elephant/` (ignored) |
| MediaPipe pose model | Bundled with the starter: `DigiPhantStarter/Tracking/pose_landmarker_full.task` | Used in place |
| MediaPipe gesture model | Downloaded from Google by the setup script | `Tracking/gesture_recognizer.task` (ignored) |
| MP4 encoder | `DigiPhantStarter/Tracking/encode_recording.py` (unmodified) | Used in place |
| Cincinnati Hippo model (licensed CGTrader asset) | Team Drive folder `3d-hippopotamus-model` | `Assets/StudentWork/CincinnatiHippo/Model/` (FBX and PNGs ignored) |

`Tools/restore_starter.sh` performs every row above. It never overwrites existing files, so it is
safe to re-run. `Assets/DigiPhant/` is **not** restored from the starter: the tracked copy is adapted
(see below) and must not be replaced with the reference copy.

The hippo model's `.meta` files and `Hippo.mat` are tracked even though the model is not. This keeps
its GUIDs fixed, so the tracked `CincinnatiHippo.unity` scene finds the model after the restore. Put
the model in place **before** opening Unity for the first time: if Unity opens without it, it deletes
the orphaned `.meta` files. If that happens, run `git checkout -- Assets/StudentWork/CincinnatiHippo`,
restore the model, and reopen Unity.

## Running it

- **Launch:** `Tools/open_unity_mac.command`, not Unity Hub. On macOS, launching through the Hub makes
  the camera request belong to the Hub, which has no camera entry, so access is silently denied. The
  script refuses to run if Unity already has this project open, or if setup has not been run.
- **Camera permission (once per machine):** with Play stopped, **DigiPhant → Student → Request Camera
  Permission For Unity**, then click Allow.
- **Scenes performed:**
  - `Assets/StudentWork/Scenes/DigiPhant_Team.unity`: savannah course, hippo river level, Fiona memorial.
  - `Assets/StudentWork/Scenes/CincinnatiHippo.unity`: the hippo escape. The Fiona memorial opens it
    in the Editor, or open it directly. Both scenes are in Build Settings.
- **Camera index:** 0 (the built-in webcam; `cameraIndex` on the camera preview component).
- **Group size:** three, with **Zoned Tracking** on.
- **Stop/restart:** stopping Play closes the Python bridge. The preview's **Retry** button reconnects
  or restarts the bridge. Only one Play session can use UDP ports 5055–5057 at a time.

## Mappings (group of three)

The camera image is split into three vertical strips, one per performer, each with its own pose
detector. P1 is the rightmost strip in the mirrored preview, then P2, then P3.

| Performer | Input | Animal |
| --- | --- | --- |
| P1 | One thumbs up / two thumbs up / thumbs down / none | Walk / run / walk backward / stop |
| P2 | Head moved side to side (nose relative to the shoulders) | Steer |
| P3 | Raise either hand (about shoulder height is a full stand) | Rear up on the hind legs |

The roles work the same for the elephant and the hippo. Facing a landmark triggers an action: the
water basin (drink, swaps to the river level), the feeding bush (eat, swaps back), the Fiona memorial
(trumpet, opens the Cincinnati scene). In the Cincinnati scene, the four escape goals are triggered
the same way.

## Calibration and tracking recovery

1. Choose the group size, select **Camera**, and wait for the performer labels.
2. Click **Set neutral pose** and hold still through the 10-second countdown: P2's head centred,
   P3's hands relaxed at their sides.
3. Recalibrate whenever performers swap places or the camera moves. Restart keeps the calibration.

If a performer is lost, their controls ease back to rest, and they resume when tracking returns. The
thumbs value is held for 0.3 s so a single missed frame doesn't stop the animal. With zoned tracking,
a body only counts for the strip its centre (hips, or shoulders in upper-body mode) is in.

## Recording

Click **Record performance** after calibration, then stop and save. The take is saved as
`Recordings/<session>/performance.mp4` (ignored by Git), encoded by the starter's
`encode_recording.py`. The frames and metadata next to it let the export be retried. Final videos
go on the team Drive and are linked from the README, never committed.

## Changes from the starter, and why

| File | Change | Reason |
| --- | --- | --- |
| `Tracking/bridge.py` | Tracked, modified copy of the starter's bridge: gesture recognizer (ThumbsGesture), HeadShift channel, zoned tracking | Thumbs for speed freed the hands and legs; head steering works seated; one detector per strip keeps roles stable in a group |
| `Assets/DigiPhant/Runtime/DigiPhantCameraPreview.cs` | Mirrored preview, gesture model path, zone lines, bottom-strip layout | Performers expect a mirror; steering direction followed from that |
| `Assets/DigiPhant/Runtime/DigiPhantController.cs` | Extra channels, live view vs. settings panel, group-role hook | New inputs and the three-person roles |
| `Assets/DigiPhant/Runtime/DigiPhantLocomotion.cs` | One clip reused for run/turn/backward, travel constraint hook, hippo support | The hippo model only has a walk clip; the course needs bounds |
| `Assets/DigiPhant/Runtime/DigiPhantRecording.cs` | Panel layout changes; paths from `DigiPhantPaths` | Fit the split control panel; recording works in the built app |
| `Assets/DigiPhant/Runtime/DigiPhantPaths.cs` | New: where the bridge, Python environment, pose model and recordings are | The starter only starts the bridge and recorder in the Editor; the built app uses `Tracking/` beside it |
| `Assets/StudentWork/` | All team scenes, scripts, editor tools and EditMode tests | New work |
| `ProjectSettings/EditorBuildSettings.asset` | The two performance scenes | Replaces the template's SampleScene |
| `Assets/StudentWork/Editor/StandaloneBuild.cs` | New: **Build Mac App** | Builds a playable app with its tracking folder (see the README) |

Git history has the full reasoning per change (`git log -- <file>`).

## Verification

**Automated (run on the submission branch):**
- Bridge unit tests: `(cd Tracking && ../DigiPhantStarter/Tracking/.venv/bin/python -m unittest test_bridge test_gestures)`. Passed.
- Unity EditMode tests (`Assets/StudentWork/Editor/Tests/`): 52 of 52 passed in the fresh checkout.
  `BuildCreatesSceneWithWiring` regenerates `CincinnatiHippo.unity` in place. Its GUID is kept, but the
  scene's internal object IDs change, so discard that diff (`git checkout -- Assets/StudentWork/Scenes/CincinnatiHippo.unity`)
  unless the rebuild was intended.

**Fresh-checkout reconstruction (2026-12-04):** cloned the repository into an empty folder, ran
`Tools/restore_starter.sh`, then opened the project in Unity 6000.6.10f1 in batch mode.
- Setup script: starter cloned at the pinned commit, elephant and Python environment restored,
  gesture model downloaded, bridge tests passed. The hippo model step was supplied by copying the same
  FBX and textures by hand (the Drive download isn't scriptable), which is what step `[5/6]` copies.
- Unity: full import and compile with no errors. Every object in both Build Settings scenes was
  checked: `DigiPhant_Team.unity` (327 objects) and `CincinnatiHippo.unity` (76 objects) have no
  missing scripts and no missing references. The hippo model loaded under its tracked GUID, and the
  elephant assets were found in `Assets/Elephant`.
- `git status` stayed clean after the restore: no heavy file became trackable.

**Mac app build (2026-12-04):** **Build Mac App** run in batch mode on a copy of the project: build
succeeded with 0 errors (136 MB app, both scenes). The bundled environment imports MediaPipe 0.10.35
and OpenCV 4.14.0, `bridge.py` runs from it, the app carries a camera usage description, and its
signature verifies. Started headless, the app loaded the team scene with no errors or warnings,
including the memorial's hippo statues. Not checked headlessly: the camera prompt, tracking and the
Game view inside the app.

**Live (by the team, on the performance machine):** three-person zoned tracking, calibration and
the group roles were tested in the final performance, recorded with the built-in recorder (see the
video link in the README). These need a real camera, Game view and performers, so they can't be
checked headlessly.

## Known limitations

- macOS only: the launch script and camera permission flow are written for macOS. Windows would need
  its own launcher.
- Camera permission is a manual GUI step on each new machine.
- Zoned tracking assumes performers stay in their strip; a body only counts for the strip its centre is in.
- The hippo model is licensed and comes from the team Drive, so the Cincinnati scene and the river
  hippo need that folder.
- One Unity editor per project folder; a second instance can't share the bridge's UDP ports.
- The Mac app is Apple Silicon only and isn't notarized: macOS asks you to confirm the first time
  (right-click → Open). Its tracking needs Python 3.14 from python.org on that Mac.
- No Windows build: the project is set up and tested on macOS only.
