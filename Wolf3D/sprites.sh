#!/bin/bash
# 動作圖：生成姿勢 → 拍照 → 打包。bash sprites.sh <暫存資料夾>
S="$1"; node sprites.mjs || exit 1
npx esbuild shoot.js --bundle --minify --format=iife --loader:.bin=binary --outfile=tmp/shoot.out.js --log-level=error || exit 1
echo '<!doctype html><meta charset=utf-8><body><script src="shoot.out.js"></script>' > tmp/shoot.html
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
timeout 60 "$E" --headless=new --user-data-dir="$S/edge3" --no-first-run --use-angle=d3d11 --virtual-time-budget=8000 --dump-dom "file:///$(cygpath -m "$PWD")/tmp/shoot.html" > tmp/dom.html 2>tmp/edge.log
python pack.py
