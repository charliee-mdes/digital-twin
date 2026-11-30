#!/bin/sh
# Open this project in the Unity editor directly (not via Unity Hub) on macOS.
# Double-click in Finder, or run: Tools/open_unity_mac.command
#
# Why: when Unity Hub launches the editor, macOS may attribute camera requests from
# Unity and the Python bridge it starts to Unity Hub, which has no camera usage entry,
# so access is silently denied and nothing appears in Privacy & Security > Camera.
# Launching Unity.app through LaunchServices makes Unity the responsible app.
#
# Unity Hub must still be installed and signed in (it provides the editor licence).
# Override the editor location with UNITY_APP=/path/to/Unity.app.
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")"
APP="${UNITY_APP:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app}"
[ -d "$APP" ] || { echo "Unity $VERSION not found at $APP. Install it via Unity Hub (or set UNITY_APP)." >&2; exit 1; }

# Never run two editors on one project.
if pgrep -f "Contents/MacOS/Unity -projectPath $ROOT\$" >/dev/null 2>&1; then
  echo "Unity is already open on this project. Quit it first (Unity > Quit), then rerun." >&2
  exit 1
fi

# Warn if one-time setup has not been run.
if [ ! -d "$ROOT/Assets/Elephant" ] || [ ! -x "$ROOT/DigiPhantStarter/Tracking/.venv/bin/python" ] || [ ! -s "$ROOT/Tracking/gesture_recognizer.task" ]; then
  echo "Setup incomplete. Run Tools/restore_starter.sh first." >&2
  exit 1
fi

open -n -a "$APP" --args -projectPath "$ROOT"
echo "Launching Unity $VERSION on $ROOT"
