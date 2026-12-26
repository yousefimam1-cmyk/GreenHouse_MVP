#!/usr/bin/env bash
# Downloads the newest finished playtest and makes one contact sheet per scenario.
# Usage: bash Tests/playtest/fetch.sh [target folder] [run id]      Needs: gh (signed in), unzip, ImageMagick.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; repo="${PLAYTEST_REPO:-yousefimam1-cmyk/GreenHouse_MVP}"; to="${1:-playtest-results}"; run="${2:-}"
if [ -z "$run" ]; then
  run=$(gh api "repos/$repo/actions/runs?per_page=60" --jq '[.workflow_runs[]|select(.name=="Playtest" and .status=="completed" and .conclusion!="cancelled")][0].id')
fi
[ -n "$run" ] && [ "$run" != null ] || { echo "no finished playtest run"; exit 1; }
echo "run $run"; mkdir -p "$to"
gh api "repos/$repo/actions/runs/$run/artifacts?per_page=50" --jq '.artifacts[]|select(.name|startswith("playtest-"))|[.id,.name]|@tsv' | while read -r id name; do
  d="$to/$name"; mkdir -p "$d"; gh api "repos/$repo/actions/artifacts/$id/zip" > "$d.zip" < /dev/null; unzip -qo "$d.zip" -d "$d"; rm "$d.zip"
  if ls "$d"/*.jpg > /dev/null 2>&1; then montage "$d"/[0-9]*.jpg -tile 5x -geometry 400x225+4+4 -label '%t' -pointsize 11 -quality 80 "$d/sheet.jpg" < /dev/null || true; fi
  [ -f "$d/results.json" ] && python3 -I "$here/summary.py" "$d/results.json" > "$d/summary.md" && head -1 "$d/summary.md"
done
echo "done: $to"
