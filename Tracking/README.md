# Tracking (gesture bridge)

`bridge.py` is the camera bridge Unity launches in Camera mode. It's a tracked copy of
`DigiPhantStarter/Tracking/bridge.py` (starter commit `4e6dab5`) with MediaPipe's
[gesture recognizer](https://ai.google.dev/edge/mediapipe/solutions/vision/gesture_recognizer) added.

It still uses the starter's Python environment (`DigiPhantStarter/Tracking/.venv`) and pose
model, so run `Tools/restore_starter.sh` first on a new machine.

## Setup

The gesture model is not in git. Download it once (internet required):

```sh
cd Tracking
../DigiPhantStarter/Tracking/.venv/bin/python bridge.py --download-model --people 1
```

Press Q to quit once the preview window opens. `gesture_recognizer.task` now sits in this folder.

## ThumbsGesture channel

Each performer gets a seventh value after the six pose channels:

| Performer's hands | Value | Elephant (forward speed mapped to ThumbsGesture) |
| --- | --- | --- |
| One thumbs up | 0.5 | Walk |
| Two thumbs up | 1 | Run |
| Thumbs down (one or two) | −1 | Walk backward |
| Thumbs up and down together, or no thumbs | 0 | Stop |

Hands are matched to the performer whose pose wrist is nearest. A thumbs value is held for
0.3 s (`--gesture-hold`) so a missed frame does not stop the elephant. Unlike the pose
channels, ThumbsGesture is not offset by the neutral pose.

## HeadShift channel

An eighth value: how far the nose sits sideways from the midpoint of the shoulders, in shoulder
widths (positive towards the image's right, the same direction as Lean). It works seated or
standing, and Unity offsets it by the neutral pose like the pose channels. In groups of two or
three, P2 steers with it (see `Assets/StudentWork/Scripts/ThreePersonRoles.cs`).

## Zoned tracking

With `--zones` (on by default from Unity: **Zoned Tracking** on the camera preview component), the
camera image is split into one vertical strip per person, and each strip gets its own pose
detector. Each detector only has to find one person, and the strip decides the role: P1 is the
rightmost strip in the mirrored preview, then P2, then P3. People must stay in their own strip;
white lines in the preview mark the boundaries. Each strip detector also sees 8% of the
neighbouring strips (`--zone-overlap`), so arms reaching across a line stay tracked. A body only
counts for the strip its center (hips, or shoulders in upper-body mode) is in. Untick Zoned
Tracking to go back to whole-image tracking with left-to-right ordering.

## Tests

```sh
cd Tracking
../DigiPhantStarter/Tracking/.venv/bin/python -m unittest test_bridge test_gestures
```
