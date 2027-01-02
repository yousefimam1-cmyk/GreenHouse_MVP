#!/usr/bin/env bash
# Runs the Linux player in ./player with the robot on software Vulkan -> ./out
set -u
mkdir -p out /tmp/vklayer
icd=$(ls /usr/share/vulkan/icd.d/lvp_icd*.json | head -1)
cp Tests/ci/vklayer/*.json /tmp/vklayer/
gcc -shared -fPIC -O1 -o /tmp/vklayer/libgpu_type_layer.so Tests/ci/vklayer/gpu_type_layer.c || exit 1
export VK_ICD_FILENAMES="$icd" VK_DRIVER_FILES="$icd" VK_LAYER_PATH=/tmp/vklayer VK_INSTANCE_LAYERS=VK_LAYER_unityroom_gpu_type
chmod +x player/UnityRoom
timeout -k 20 30m xvfb-run -a -s "-screen 0 1280x720x24" player/UnityRoom -force-vulkan -logFile "$PWD/out/Player.log" \
  -robot -out "$PWD/out" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
echo "player exit code $?" | tee out/exit.txt
