#!/usr/bin/env bash
# Runs every model script in models/ and writes FBX files into the Unity project (Assets/Models/Blender).
#   tools/blender/build.sh            all models
#   tools/blender/build.sh water_tank one model
set -euo pipefail
HERE=$(cd "$(dirname "$0")" && pwd)
OUT="$HERE/../../unity/NaeDosi/Assets/Models/Blender"
mkdir -p "$OUT"
for f in "$HERE"/models/${1:-*}.py; do
  /opt/blender/blender -b --factory-startup --python "$f" -- "$OUT" 2>&1 | grep -E "^(MODEL|Error|Traceback)" || true
done
