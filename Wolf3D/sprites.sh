#!/bin/bash
# 動作圖：生成姿勢 → 分批拍照 → 打包。bash sprites.sh <動物> <暫存資料夾>
A="$1"; S="$2"; P=${PARTS:-10}; T=tmp/$A; [ -f "$A.mjs" ] || { echo "沒有 $A.mjs"; exit 1; }
rm -rf $T/p[0-9]*; mkdir -p dist; PARTS=$P node sprites.mjs $A || exit 1
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
one() {
  local d=$T/p$1
  sed "s#./tmp/scene#./scene#; s#./studio.js#../../../studio.js#" shoot.js > $d/shoot.js
  npx esbuild $d/shoot.js --bundle --minify --format=iife --loader:.bin=binary --outfile=$d/shoot.out.js --log-level=error || return 1
  echo '<!doctype html><meta charset=utf-8><body><script src="shoot.out.js"></script>' > $d/shoot.html
  timeout 80 "$E" --headless=new --user-data-dir="$S/edge_$A$1" --no-first-run --use-angle=d3d11 --virtual-time-budget=8000 --dump-dom "file:///$(cygpath -m "$PWD")/$d/shoot.html" > $d/dom.html 2>$d/edge.log
  python pack.py $A $1
}
for ((a = 0; a < P; a += 3)); do for ((k = a; k < a + 3 && k < P; k++)); do one $k & done; wait; done # 一次三份，不把電腦塞滿；每份不能超過 576 格，否則圖太高瀏覽器畫不出來
python pack.py $A all
