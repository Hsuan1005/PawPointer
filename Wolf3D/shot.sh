#!/bin/bash
# 開發用：建置 → 背景瀏覽器輸出三視圖 → 比對
S="$1"; node build.mjs || exit 1
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
rm -f "$S/cmp/me.png"
timeout 40 "$E" --headless=new --user-data-dir="$S/edge" --no-first-run --use-angle=d3d11 --hide-scrollbars --force-device-scale-factor=1 --window-size=1344,900 --virtual-time-budget=4000 --screenshot="$S/cmp/me.png" "file:///$(cygpath -m "$PWD")/dist/wolf_preview.html#sheet" 2>/dev/null
python compare.py "$S/cmp"
