#!/bin/sh
# Restore heavy shared assets omitted from this repository (macOS/Linux).
# Run from anywhere; operates on the Unity project root containing this script's parent.
# Never overwrites existing files: tracked Assets/DigiPhant adaptations are left untouched.
set -eu

STARTER_URL="https://github.com/kommanderpi/studentstarter.git"
STARTER_COMMIT="4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f"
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
echo "Starter at $(git -C DigiPhantStarter rev-parse HEAD)"

# 2. Elephant asset + original metadata (only if absent).
if [ -e Assets/Elephant ] || [ -e Assets/Elephant.meta ]; then
  echo "Assets/Elephant already present; not overwriting."
else
  cp -R DigiPhantStarter/Elephant Assets/Elephant
  cp DigiPhantStarter/Elephant.meta Assets/Elephant.meta
  echo "Restored Assets/Elephant and Assets/Elephant.meta"
fi

# Assets/DigiPhant is tracked in this repo (possibly adapted) and is NOT copied from the starter.
[ -d Assets/DigiPhant ] || echo "WARNING: Assets/DigiPhant missing — it should come from this repository." >&2

# 3. Python environment for tracking + MP4 export (pose model is bundled in the starter).
if [ ! -x DigiPhantStarter/Tracking/.venv/bin/python ]; then
  "$PYTHON" -m venv DigiPhantStarter/Tracking/.venv
  DigiPhantStarter/Tracking/.venv/bin/python -m pip install -q -r DigiPhantStarter/Tracking/requirements.txt
fi
DigiPhantStarter/Tracking/.venv/bin/python -m pip check
DigiPhantStarter/Tracking/.venv/bin/python -c "import cv2, mediapipe; print('MediaPipe', mediapipe.__version__, 'OpenCV', cv2.__version__)"
ls -l DigiPhantStarter/Tracking/pose_landmarker_full.task
echo "Restore complete. Open the project in Unity 6000.6.10f1 and open Assets/StudentWork/Scenes/DigiPhant_Team.unity"
