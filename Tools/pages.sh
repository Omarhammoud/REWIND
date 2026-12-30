#!/bin/bash
# Copies Builds/Web to an empty folder in the form that GitHub Pages needs. Make a web build first: Rewind > Build Web Preview.
#   bash Tools/pages.sh <folder>
# Pages cannot say that a file is zipped, so the game's files are unzipped here.
set -e
WEB="$(cd "$(dirname "$0")/../Builds/Web" && pwd)"; OUT="${1:?Give an empty folder}"
mkdir -p "$OUT"; [ -z "$(ls -A "$OUT" | grep -v '^\.git$')" ] || { echo "$OUT is not empty"; exit 1; }
cp -r "$WEB/." "$OUT/"; gunzip "$OUT"/Build/*.gz
sed -i -E 's#(Build/[A-Za-z0-9_.]+)\.gz"#\1"#' "$OUT/index.html"
touch "$OUT/.nojekyll"
