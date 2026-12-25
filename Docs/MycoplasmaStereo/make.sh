#!/bin/bash
# Remakes "Mycoplasma turning in a box_alpha.mp4", the stereo (side by side) video of the Mycoplasma cell turning in a
# mixed reality box, see-through around the box, and puts it in the Viewer's Spatial Videos. See README.md for how it works.
#
#   Docs/MycoplasmaStereo/make.sh [SOURCE.mp4]
#
# Needs ffmpeg (with libx265), Blender 5 and a Python with numpy, scipy and OpenCV (the "sharp" conda env has them).
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SRC="${1:-$HOME/Documents/GRANTS/Goodsell-cellpack/Re _Modeling_mature_RBC/mycoplasma-model.mp4}"
PY="${PY:-$HOME/miniforge3/envs/sharp/bin/python}"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
WORK="${WORK:-${TMPDIR:-/tmp}/mycoplasma-stereo}"
OUT="$ROOT/Assets/StreamingAssets/Viewer/Spatial Videos/Mycoplasma turning in a box_alpha.mp4"
mkdir -p "$WORK"

echo "[Mycoplasma] 1/3 measuring the turn"
"$PY" -I "$HERE/measure_turn.py" "$SRC" "$WORK/turn.json" 441

echo "[Mycoplasma] 2/3 rendering the box for each eye"
"$BLENDER" -b --factory-startup -P "$HERE/render_box.py" -- "$WORK/box" 256 > "$WORK/box_render.log" 2>&1

echo "[Mycoplasma] 3/3 putting the cell in the box and encoding"
"$PY" -I "$HERE/make_stereo.py" "$SRC" "$WORK/turn.json" "$WORK/box" "$OUT"
ls -la "$OUT"
