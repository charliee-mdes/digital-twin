# digitalTwin: DigiPhant collective digital twin

A Unity 6000.6.10f1 (URP) project. Performers tracked by a webcam control a rigged
elephant walking through a savannah course. Tracking uses MediaPipe pose and gesture
recognition, run by a local Python bridge that Unity starts automatically.

**Team:** Team Fiona. **Members:** Charlie Eshleman, Navya Batra, Jordan Panzier.

| Item | Link / value |
| --- | --- |
| Project repository | https://github.com/charliee-mdes/digital-twin (default branch `main`) |
| Instructor starter | https://github.com/kommanderpi/studentstarter.git @ `4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f` |
| Unity editor | 6000.6.10f1, Universal Render Pipeline |
| Python | 3.14 (MediaPipe 0.10.35, OpenCV 4.14.0.94) |
| Tested on | macOS 26, Apple Silicon |
| Final performance video (Google Drive) | https://drive.google.com/file/d/1ztJooHbz9gTg2qurOVNyQso1HJOyFxuT/view?usp=drive_link |
| Performance scenes | `Assets/StudentWork/Scenes/DigiPhant_Team.unity` and `Assets/StudentWork/Scenes/CincinnatiHippo.unity` |
| Setup record | [DIGIPHANT_SETUP.md](DIGIPHANT_SETUP.md): tested versions, mappings, changes from the starter, verification, limitations |
| Other documents | [Assets/DigiPhant/README.md](Assets/DigiPhant/README.md) (controls, calibration, recording), [Tracking/README.md](Tracking/README.md) (gesture and zone channels) |

Videos and recording frames are **not** stored in Git. They live in the team's Drive folder.

## Quick start (macOS)

### 0. Prerequisites (once per machine)

- **Unity Hub**, signed in, with editor **6000.6.10f1** installed at the default
  location (`/Applications/Unity/Hub/Editor/6000.6.10f1/`).
- **Python 3.14** on `PATH` as `python3.14`, from the
  [python.org installer](https://www.python.org/downloads/) or `brew install python@3.14`.
- **git** (Xcode Command Line Tools) and a webcam.

### 1. Clone and set up (once per clone)

```sh
git clone https://github.com/charliee-mdes/digital-twin.git
cd digital-twin
Tools/restore_starter.sh
```

`restore_starter.sh` restores everything Git leaves out, and is safe to re-run:

1. Clones the instructor starter into `DigiPhantStarter/` at the pinned commit.
2. Copies the elephant asset into `Assets/Elephant` (never overwrites).
3. Creates the Python environment at `DigiPhantStarter/Tracking/.venv` and installs the pinned packages.
4. Downloads the MediaPipe gesture model to `Tracking/gesture_recognizer.task`.
5. Copies the Cincinnati Hippo model in, if you have it (see [Cincinnati Hippo mode](#cincinnati-hippo-mode)).
6. Runs the bridge's unit tests.

If `python3.14` is somewhere else, run `PYTHON=/path/to/python3.14 Tools/restore_starter.sh`.

### 2. Open Unity with the script (not Unity Hub)

```sh
Tools/open_unity_mac.command      # or double-click it in Finder
```

**Always open the project this way.** If Unity Hub launches the editor, macOS can
attribute the camera request to Unity Hub, which has no camera permission entry.
The camera is then silently denied and Unity never appears under
System Settings → Privacy & Security → Camera. The script launches `Unity.app`
directly, so macOS asks on behalf of Unity, and the Python bridge Unity starts
inherits that permission. The script refuses to start if Unity is already open on
this project, or if step 1 has not been run.

The first open imports the project, which takes several minutes.

### 3. Grant camera permission (once per machine)

1. In Unity, with Play **stopped**, choose **DigiPhant → Student → Request Camera Permission For Unity**.
2. Click **Allow** in the macOS prompt. The Console should show
   `Unity camera authorization = True`.
3. If no prompt appeared or it says `False`: open System Settings → Privacy & Security →
   Camera, switch **Unity** on, then quit Unity and reopen it with the script.

### 4. Run

1. Open **`Assets/StudentWork/Scenes/DigiPhant_Team.unity`**, the team scene.
2. Press **Play**. The bridge starts automatically and the webcam preview appears in the Game view.
3. Choose the group size, select **Camera**, stand in frame, and click **Set neutral pose**.
   Hold still through the 10-second countdown.
4. Drive the elephant:

   | Performer's hands | Elephant |
   | --- | --- |
   | One thumbs up | Walk |
   | Two thumbs up | Run |
   | Thumbs down | Walk backward |
   | No thumbs, or one up and one down | Stop |

   Lean sideways to steer. Body-part controls (legs, head, trunk, ears, tail) follow
   the default DigiPhant mapping. Without a camera, use **Test sliders** instead.

   **Groups of two or three** (set the group size in the panel) share the job. These roles drive
   whichever animal is out, elephant or hippo:

   | Performer | Role |
   | --- | --- |
   | P1 | Speed: one thumbs up walks, two run, thumbs down backs up |
   | P2 | Steering: move your head side to side |
   | P3 (three only) | Stand up: raise either hand to rear the animal up on its hind legs (elephant and hippo) |

   Everyone holds still for the neutral pose, with P2's head centred and P3's hands relaxed at their sides.
   If head steering turns the wrong way, tick **Invert Head Steering** on the
   **Three Person Roles** component. **Stand Sensitivity** sets how high P3 must raise a hand;
   **Stand Degrees** on the **Stand Up** component sets how far the animal rears.
5. Stopping Play also closes the bridge.

## Playable Mac app

In Unity choose **DigiPhant → Student → Build Mac App** (Apple Silicon). It writes `Builds/DigiPhant/`, which
Git ignores:

| Item | What it is |
| --- | --- |
| `DigiPhant.app` | Both performance scenes, team scene first |
| `Tracking/` | The bridge, recording encoder, MediaPipe models and a Python environment for this Mac |
| `setup_tracking.command` | Sets up `Tracking/.venv` on another Mac (needs Python 3.14 from python.org) |
| `HOW TO PLAY.txt` | Steps for someone who only has the app |

The hippo model must be restored before building, so the build includes it. To share the build, zip
`Builds/DigiPhant` without `Tracking/.venv`. Whoever opens it runs `setup_tracking.command` once, then
right-clicks the app and chooses **Open** (it is signed ad hoc, not notarized). Recordings from the app
go to `Recordings/` beside it.

## What's in the team scene

- **Savannah course:** a static environment from the starter (`Assets/SavannahCourse`).
- **Chase camera** that follows the elephant, and **occlusion hiding**, which fades
  trees and landmarks that block the view.
- **Landmark actions:** facing the water basin plays *drink*; facing the feeding bush plays *eat*.
- **Action camera:** when the elephant drinks or eats, the camera eases round to a side-on shot
  of the elephant and the landmark. It holds through the animation and any level swap, then eases
  back to the follow view. Tune it on the elephant's **Action Camera** component, which is added
  automatically in Play.
- **Hippo river level:** drinking at the basin swaps the savannah for a river level.
  Eating at the bush there swaps it back. The level is built at runtime and nothing is saved.
- **Fiona memorial:** just past the finish arch, a memorial to Fiona the hippo: two stone hippos on a
  blue pad with flowers, under a pergola of string lights. Walk up and face it: the elephant trumpets
  for her, then the **Cincinnati Hippo** scene opens. It is built at Play (`FionaMemorial.cs`); the
  statues need the hippo model (see below). Opening the scene works in the Editor; a standalone build
  would also need `CincinnatiHippo.unity` in Build Settings.
- **Gesture travel:** thumbs gestures from `Tracking/bridge.py` (see [Tracking/README.md](Tracking/README.md)).
- **Control panel** split into a live view and settings, with an optional bottom-strip layout.
- **Recording:** **Record performance** saves `Recordings/<session>/performance.mp4` (ignored by Git).

## Cincinnati Hippo mode

A separate demo scene: performers drive a hippo out of the fictional **Queen City Zoo**, along a
downtown street of colourful rowhouses, past a fountain plaza and a chili parlor, to the riverfront.
The look is a bright cartoon zoo-escape caper (original art; nothing is taken from any film).

**Set up (once per clone).** The hippo is a licensed CGTrader model and is **not in Git**. Get the
`3d-hippopotamus-model` folder from the team Drive, put it in `~/Downloads` (or set `HIPPO_SOURCE`),
then run `Tools/restore_starter.sh`. Step `[5/6]` copies it to `Assets/StudentWork/CincinnatiHippo/Model/`.

**The scene** `Assets/StudentWork/Scenes/CincinnatiHippo.unity` is tracked, as performed. It is generated
from the team scene, so the controls panel, calibration, camera and recording work the same. The model's
`.meta` files are tracked too, so the scene finds the restored model. Restore the model **before** the first
time Unity opens the project; otherwise Unity deletes those orphaned `.meta` files (undo with
`git checkout -- Assets/StudentWork/CincinnatiHippo`). After changing the team scene or the builder, regenerate it with
**DigiPhant → Student → Build Cincinnati Hippo Scene**. It overwrites the scene in place and keeps its GUID.
**Validate Cincinnati Hippo Scene** checks the wiring.

**Perform.** Press Play, select **Camera**, set the neutral pose, then:

| Performer's hands | Hippo |
| --- | --- |
| One thumbs up | Walk |
| Two thumbs up | Run |
| Thumbs down | Walk backward |
| No thumbs | Stop |

Lean sideways to steer. Body-part controls are off for the hippo. It yawns, swishes its tail and
shakes its head on its own. The **Escape plan** checklist (top right) ticks off: break out of the zoo
(walk through the gate), splash in the fountain, visit the chili parlor, and reach the river. Reaching
the river shows the time and a **Restart** button (Restart keeps the calibration). Goals can be done
in any order; walk up to each landmark and face it.

Code: `Assets/StudentWork/Scripts/CincinnatiHippo/` (course, goals, game overlay, hippo behaviour),
`Assets/StudentWork/Editor/CincinnatiHippoSceneBuilder.cs` and `HippoModelImporter.cs`. Tests: Unity Test
Runner → EditMode (`Assets/StudentWork/Editor/Tests/`).

## Repository layout

| Path | Tracked? | Contents |
| --- | --- | --- |
| `Assets/StudentWork/` | yes | Both performance scenes, scripts, editor tools and tests. **Put new work here.** |
| `Assets/StudentWork/CincinnatiHippo/Model/` | `.meta` + `Hippo.mat` only | Licensed hippo model, restored from the team Drive |
| `Assets/DigiPhant/` | yes | Starter runtime/editor scripts, adapted for this project (gestures, mirrored preview). Reference scene `Scenes/DigiPhant.unity` |
| `Assets/SavannahCourse/` | yes | Static savannah course package from the starter |
| `Tracking/` | yes (except `*.task`) | Tracked bridge with gesture recognition and its tests |
| `Tools/` | yes | `restore_starter.sh` (setup), `open_unity_mac.command` (launch) |
| `Assets/Elephant/` | no | Elephant asset, restored from the starter |
| `DigiPhantStarter/` | no | Starter clone: Python environment, pose model, MP4 encoder |
| `Library/`, `Temp/`, `Logs/`, `UserSettings/` | no | Unity-generated |

## Group reflection

**Tested improvement: zoned tracking.** With three people, one pose detector over the whole image
didn't reliably find all three performers, and roles were assigned by left-to-right order. The bridge
now splits the image into one vertical strip per person, each with its own detector, and the strip
decides the role. Each detector also sees 8% of the neighbouring strips, so an arm reaching across a
line stays tracked. Tested with new bridge unit tests (`test_bridge`) and live with all three
performers in the final performance video.

**Remaining limitation: performers have to stay in their strip.** The strips are fixed, and a body
only counts for the strip its centre is in. If someone crosses a line, they count for the wrong role or
for none, so the choreography can't have people trade places or move freely across the frame.
Following each body across the lines, instead of using fixed strips, would remove that constraint.

## Troubleshooting

- **"Camera stopped… check camera permission" in the preview:** redo step 3. Close other
  apps using the webcam (Zoom, FaceTime, Photo Booth), then click **Retry**.
- **Unity isn't listed under Privacy & Security → Camera:** Unity was probably opened from
  Unity Hub. Quit it and reopen it with `Tools/open_unity_mac.command`. To start the
  permission over: `tccutil reset Camera com.unity3d.UnityEditor5.x`, then reopen and redo step 3.
- **"Gesture model missing" or "Python environment missing":** run `Tools/restore_starter.sh`.
- **Wrong camera:** run the bridge by hand with `--camera 1` (see below), quit it with Q, and
  update the camera index used in Unity if needed.
- **No elephant movement:** select **Camera**, then recalibrate. Only one Play session can use
  UDP ports 5055–5057 at a time.
- **Pink materials or missing elephant:** `Assets/Elephant` is missing. Run the setup script
  and let Unity reimport.

Test the camera and bridge without Unity:

```sh
DigiPhantStarter/Tracking/.venv/bin/python Tracking/bridge.py --people 1 --upper-body-only   # Q to quit
(cd Tracking && ../DigiPhantStarter/Tracking/.venv/bin/python -m unittest test_bridge test_gestures)
```

More detail: [Assets/DigiPhant/README.md](Assets/DigiPhant/README.md) (controls, calibration,
mappings, recording) and [Tracking/README.md](Tracking/README.md) (gesture channel).

## Working on the project

- Work on a feature branch, open a pull request into `main`, and delete the branch after merging.
- Never open two Unity editors on the same project folder.
- Save scenes with Play stopped. Commit `.meta` files together with their assets.
- When `main` changes a scene you have open, choose **Reload** when Unity asks.
