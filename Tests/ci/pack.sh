#!/usr/bin/env bash
# Moves the built player (the folder that holds *_Data) to ./player. Usage: pack.sh <exe name in ./player>
set -eu
sudo chown -R "$USER" build
data=$(find build -type d -name '*_Data' | head -1)
[ -n "$data" ] || { echo "::error::no player found under build/"; exit 1; }
base=${data%_Data}
mv "$(dirname "$data")" player
rm -rf player/*DoNotShip* player/*DontShip*
name=$(basename "$base")
for f in "$name" "$name.x86_64" "$name.exe"; do
  [ -f "player/$f" ] || continue
  if [ "$f" != "$1" ]; then
    mv "player/$f" "player/$1"
    mv "player/${name}_Data" "player/${1%.*}_Data" 2>/dev/null || true
  fi
  exit 0
done
echo "::error::no executable beside $data"; exit 1
