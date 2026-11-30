#!/bin/sh
# One-time setup after cloning (macOS/Linux): restores everything this repository omits.
#   1. Instructor starter clone (DigiPhantStarter/, pinned commit) beside Assets/
#   2. Elephant asset (Assets/Elephant + .meta), copied from the starter
#   3. Python environment for tracking + MP4 export (DigiPhantStarter/Tracking/.venv)
#   4. MediaPipe gesture model (Tracking/gesture_recognizer.task)
#   5. Python tests for the tracked bridge
# Safe to re-run: each step is skipped when already done; existing files are never overwritten.
# Override the interpreter with PYTHON=/path/to/python3.14 if needed.
set -eu

STARTER_URL="https://github.com/kommanderpi/studentstarter.git"
STARTER_COMMIT="4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f"
GESTURE_MODEL_URL="https://storage.googleapis.com/mediapipe-models/gesture_recognizer/gesture_recognizer/float16/latest/gesture_recognizer.task"
PYTHON="${PYTHON:-python3.14}"

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
[ -d Assets ] && [ -d ProjectSettings ] || { echo "Not a Unity project root: $ROOT" >&2; exit 1; }

# 1. Starter clone beside Assets, at the recorded commit.
if [ ! -d DigiPhantStarter/.git ]; then
  git clone "${STARTER_SOURCE:-$STARTER_URL}" DigiPhantStarter
fi
git -C DigiPhantStarter fetch --quiet origin "$STARTER_COMMIT" 2>/dev/null || true
git -C DigiPhantStarter checkout --quiet "$STARTER_COMMIT"
echo "[1/5] Starter at $(git -C DigiPhantStarter rev-parse HEAD)"

# 2. Elephant asset + original metadata (only if absent).
if [ -e Assets/Elephant ] || [ -e Assets/Elephant.meta ]; then
  echo "[2/5] Assets/Elephant already present; not overwriting."
else
  cp -R DigiPhantStarter/Elephant Assets/Elephant
  cp DigiPhantStarter/Elephant.meta Assets/Elephant.meta
  echo "[2/5] Restored Assets/Elephant and Assets/Elephant.meta"
fi
# Assets/DigiPhant is tracked in this repo (adapted) and is NOT copied from the starter.
[ -d Assets/DigiPhant ] || echo "WARNING: Assets/DigiPhant missing; it should come from this repository." >&2

# 3. Python environment (pose model is bundled in the starter).
VENV_PY=DigiPhantStarter/Tracking/.venv/bin/python
if [ ! -x "$VENV_PY" ]; then
  command -v "$PYTHON" >/dev/null 2>&1 || {
    echo "Python 3.14 not found ('$PYTHON'). Install it from https://www.python.org/downloads/ (or: brew install python@3.14)," >&2
    echo "or rerun with PYTHON=/path/to/python3.14 $0" >&2
    exit 1
  }
  "$PYTHON" -m venv DigiPhantStarter/Tracking/.venv
  "$VENV_PY" -m pip install -q --upgrade pip
  "$VENV_PY" -m pip install -q -r DigiPhantStarter/Tracking/requirements.txt
fi
"$VENV_PY" -m pip check
"$VENV_PY" -c "import sys, cv2, mediapipe; print('[3/5] Python', sys.version.split()[0], '| MediaPipe', mediapipe.__version__, '| OpenCV', cv2.__version__)"
[ -f DigiPhantStarter/Tracking/pose_landmarker_full.task ] || { echo "Pose model missing from the starter clone." >&2; exit 1; }

# 4. Gesture model for Tracking/bridge.py (not in git; ~8 MB download).
if [ -s Tracking/gesture_recognizer.task ]; then
  echo "[4/5] Gesture model already present."
else
  curl -fL --retry 3 -o Tracking/gesture_recognizer.download "$GESTURE_MODEL_URL"
  mv Tracking/gesture_recognizer.download Tracking/gesture_recognizer.task
  echo "[4/5] Downloaded Tracking/gesture_recognizer.task"
fi

# 5. Bridge tests (no camera needed).
(cd Tracking && "../$VENV_PY" -m unittest -q test_bridge test_gestures)
echo "[5/5] Bridge tests passed."

echo
echo "Setup complete. Next: open Unity with Tools/open_unity_mac.command (not Unity Hub),"
echo "grant camera access via DigiPhant > Student > Request Camera Permission For Unity,"
echo "then open Assets/StudentWork/Scenes/DigiPhant_Team.unity and press Play."
