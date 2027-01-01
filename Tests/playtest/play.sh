#!/usr/bin/env bash
# Runs the Linux player in ./Mazraa with the robot tester. Usage: play.sh <scenario> <en|ar> <WxH>   -> ./out
set -u
scenario="$1"; lang="${2:-en}"; res="${3:-1280x720}"
[[ "$res" =~ ^[0-9]{3,4}x[0-9]{3,4}$ ]] || res=1280x720
[[ "$lang" =~ ^(en|ar)$ ]] || lang=en
extra=(); for a in ${EXTRA:-}; do [[ "$a" =~ ^-?[A-Za-z0-9._-]+$ ]] && extra+=("$a"); done   # words only
W=${res%x*}; H=${res#*x}
out="$PWD/out"; mkdir -p "$out"
managed=Mazraa/Mazraa_Data/Managed

# 1. today's test steps -> Managed/MazraaPlaytestHot.dll (falls back to the steps built into the player)
refs=(); for d in "$managed"/*.dll; do
  case "$(basename "$d")" in MazraaPlaytestHot.dll|System.Private*) ;; *) refs+=("-r:$d");; esac; done
urp=(); ls "$managed" | grep -q RenderPipelines.Universal.Runtime && ! ls "$managed" | grep -q HighDefinition.Runtime && urp=(-d:MAZRAA_URP)   # the phone picture
mcs -noconfig -nostdlib -langversion:Latest -target:library -nowarn:0436,0414,0649,0169,1685,1701,1702 -d:UNITY_5_3_OR_NEWER ${urp[@]+"${urp[@]}"} \
  -out:/tmp/hot.dll "${refs[@]}" Assets/Scripts/Testing/SladePlaytest*.cs > "$out/compile.log" 2>&1 \
  && cp /tmp/hot.dll "$managed/MazraaPlaytestHot.dll" && rm "$out/compile.log" \
  || { echo "::warning::test steps did not compile, using the built-in ones"; grep -m5 error "$out/compile.log"; }

# 2. software Vulkan on a virtual screen
export VK_ICD_FILENAMES=$(ls /usr/share/vulkan/icd.d/lvp_icd*.json | head -1) VK_DRIVER_FILES=$(ls /usr/share/vulkan/icd.d/lvp_icd*.json | head -1)
mkdir -p /tmp/vklayer && cp Tests/playtest/vklayer/*.json /tmp/vklayer/ && gcc -shared -fPIC -O1 -o /tmp/vklayer/libgpu_type_layer.so Tests/playtest/vklayer/gpu_type_layer.c
export VK_LAYER_PATH=/tmp/vklayer VK_INSTANCE_LAYERS=VK_LAYER_MAZRAA_gpu_type   # Unity refuses CPU-type devices
export DISPLAY=:99 LP_NUM_THREADS=4
Xvfb :99 -screen 0 "${W}x${H}x24" -nolisten tcp > /dev/null 2>&1 & sleep 2
vulkaninfo --summary 2>/dev/null | grep -E 'deviceName|apiVersion|driverInfo' | tee "$out/gpu.txt"
ffmpeg -loglevel error -y -f x11grab -framerate 1 -video_size "$res" -i :99 -c:v libx264 -preset ultrafast -crf 30 -g 60 /tmp/screen.mkv & rec=$!

chmod +x Mazraa/Mazraa.x86_64
[[ "$scenario" == shot_* ]] && PLAY_TIMEOUT=130m
timeout -k 20 "${PLAY_TIMEOUT:-80m}" ./Mazraa/Mazraa.x86_64 -force-vulkan -screen-fullscreen 0 -screen-width "$W" -screen-height "$H" \
  -logFile "$out/Player.log" -mazraa-playtest -mazraa-scenario "$scenario" -mazraa-lang "$lang" -mazraa-out "$out" ${extra[@]+"${extra[@]}"}
code=$?
echo "player exit code $code" | tee "$out/exit.txt"

# 3. pack small: PNG -> JPG, 10x time-lapse
kill -INT $rec 2>/dev/null; wait $rec 2>/dev/null
ffmpeg -loglevel error -y -i /tmp/screen.mkv -vf "setpts=PTS/10,fps=10,scale=960:-2" -c:v libx264 -crf 30 -preset veryfast -pix_fmt yuv420p "$out/timelapse.mp4" || true
find "$out" -name '*.png' | while read -r f; do convert "$f" -quality 85 "${f%.png}.jpg" && rm "$f"; done
ls "$out"/clip_*.mp4 >/dev/null 2>&1 && python3 Tests/playtest/motion.py "$out"
gzip -k9 "$out/Player.log" 2>/dev/null && [ "$(stat -c %s "$out/Player.log")" -gt 3000000 ] && { tail -c 1500000 "$out/Player.log" > "$out/Player.tail.log"; rm "$out/Player.log"; }
ls -la "$out" | head -80
[ -f "$out/results.json" ] && python3 Tests/playtest/summary.py "$out/results.json" | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
exit 0
