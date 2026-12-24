#!/bin/bash
# CC0 sources of the people pipeline. Usage: bash fetch.sh DIR
set -e
D=${1:?dir}; mkdir -p "$D/work" "$D/sys"
git clone --depth 1 --filter=blob:none https://github.com/makehumancommunity/makehuman "$D/mh"
curl -sfL -o "$D/sys.zip" https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip && unzip -qo "$D/sys.zip" -d "$D/sys"
git clone --depth 1 https://github.com/J-Ponzo/gltf-universal-animation-library "$D/ual"   # glTF mirror of Quaternius' CC0 library
gcc -O3 -ffast-math -march=native -shared -fPIC -o "$D/work/fast.so" "$(dirname "$0")/fast.c" -lm
