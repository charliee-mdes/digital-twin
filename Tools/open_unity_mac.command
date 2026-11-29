#!/bin/sh
# Open this project in the Unity editor directly (not via Unity Hub) on macOS.
# Why: when Unity Hub launches the editor, macOS may attribute camera requests from
# Unity and the Python bridge it starts to Unity Hub, which has no camera usage entry,
# so access is silently denied and nothing appears in Privacy & Security > Camera.
# Launching Unity.app through LaunchServices makes Unity the responsible app.
# Quit any open Unity instance of this project first (never run two on one project).
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")"
APP="${UNITY_APP:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app}"
[ -d "$APP" ] || { echo "Unity $VERSION not found at $APP (set UNITY_APP)" >&2; exit 1; }
open -n -a "$APP" --args -projectPath "$ROOT"
