#!/usr/bin/env bash
# Two copies of the Linux player in ./Mazraa play one farm: "host" and "guest", each with its own home (save, settings) and its
# own screen. Usage: coop.sh <en|ar>   -> ./out/host and ./out/guest. The guest is frozen from outside when it asks for it
# (a phone in the background). Steps: Assets/Scripts/Testing/SladePlaytestCoop.cs
set -u
lang="${1:-en}"; [[ "$lang" =~ ^(en|ar)$ ]] || lang=en
W=960; H=540; out="$PWD/out"; coop=/tmp/mazraa-coop; managed=Mazraa/Mazraa_Data/Managed; mkdir -p "$out" "$coop"
refs=(); for d in "$managed"/*.dll; do case "$(basename "$d")" in MazraaPlaytestHot.dll|System.Private*) ;; *) refs+=("-r:$d");; esac; done
mcs -noconfig -nostdlib -langversion:Latest -target:library -nowarn:0436,0414,0649,0169,1685,1701,1702 -d:UNITY_5_3_OR_NEWER \
  -out:/tmp/hot.dll "${refs[@]}" Assets/Scripts/Testing/SladePlaytest*.cs > "$out/compile.log" 2>&1 \
  && cp /tmp/hot.dll "$managed/MazraaPlaytestHot.dll" && rm "$out/compile.log" \
  || { echo "::warning::test steps did not compile, using the ones built into the player"; grep -m5 -i error "$out/compile.log"; }
export VK_ICD_FILENAMES=$(ls /usr/share/vulkan/icd.d/lvp_icd*.json | head -1) VK_DRIVER_FILES=$(ls /usr/share/vulkan/icd.d/lvp_icd*.json | head -1)
mkdir -p /tmp/vklayer && cp Tests/playtest/vklayer/*.json /tmp/vklayer/ && gcc -shared -fPIC -O1 -o /tmp/vklayer/libgpu_type_layer.so Tests/playtest/vklayer/gpu_type_layer.c
export VK_LAYER_PATH=/tmp/vklayer VK_INSTANCE_LAYERS=VK_LAYER_MAZRAA_gpu_type LP_NUM_THREADS=2
chmod +x Mazraa/Mazraa.x86_64; declare -A pid rec; n=90
for who in host guest; do
  n=$((n+1)); mkdir -p "$out/$who" "/tmp/home-$who"; Xvfb :$n -screen 0 ${W}x${H}x24 -nolisten tcp > /dev/null 2>&1 & sleep 1
  ffmpeg -loglevel error -y -f x11grab -framerate 1 -video_size ${W}x${H} -i :$n -c:v libx264 -preset ultrafast -crf 30 -g 60 /tmp/$who.mkv < /dev/null & rec[$who]=$!
  HOME=/tmp/home-$who XDG_CONFIG_HOME=/tmp/home-$who/.config XDG_DATA_HOME=/tmp/home-$who/.local/share DISPLAY=:$n ./Mazraa/Mazraa.x86_64 -force-vulkan -screen-fullscreen 0 -screen-width $W -screen-height $H \
    -logFile "$out/$who/Player.log" -mazraa-playtest -mazraa-scenario coop_$who -mazraa-lang "$lang" -mazraa-out "$out/$who" -mazraa-coop "$coop" ${COOP_LAG:+-mazraa-coop-lag 1} & pid[$who]=$!
done
t0=$SECONDS; frozen=; cut=
if [ -n "${COOP_LAG:-}" ]; then   # a slow line: every packet of the game is 120 ms late (240 ms there and back) and 2 of 100 are lost
  sudo modprobe sch_netem 2>/dev/null || { sudo apt-get install -y -q "linux-modules-extra-$(uname -r)" > /dev/null 2>&1; sudo modprobe sch_netem; }
  if sudo tc qdisc add dev lo root netem delay 120ms 15ms loss 2%; then { tc qdisc show dev lo; ping -c 20 -i 0.2 127.0.0.1 | tail -2; } | tee "$out/lag.txt"; else echo "::warning::no netem on this machine, the line is NOT slow" | tee "$out/lag.txt"; fi
fi
while kill -0 ${pid[host]} 2>/dev/null || kill -0 ${pid[guest]} 2>/dev/null; do
  if [ -z "$frozen" ] && [ -f "$coop/freeze_guest" ]; then frozen=1; echo "freezing the guest at $((SECONDS-t0)) s"; kill -STOP ${pid[guest]}; sleep 45; kill -CONT ${pid[guest]}; echo "guest runs again"; fi
  if [ -z "$cut" ] && [ -f "$coop/cut_net" ]; then
    cut=1; echo "no packets for 40 s"; for d in --dport --sport; do sudo iptables -I INPUT -p udp $d 7777 -j DROP; done; echo 1 > "$coop/net_is_cut"; sleep 40; for d in --dport --sport; do sudo iptables -D INPUT -p udp $d 7777 -j DROP; done; echo "packets again"
  fi
  [ $((SECONDS-t0)) -gt ${COOP_TIMEOUT:-7800} ] && { echo "time is up"; kill ${pid[host]} ${pid[guest]} 2>/dev/null; sleep 10; kill -9 ${pid[host]} ${pid[guest]} 2>/dev/null; break; }
  [ $(( (SECONDS-t0) % 120 )) -lt 2 ] && free -m | awk 'NR==2{print "memory used " $3 " of " $2 " MB"}'
  sleep 2
done
for who in host guest; do
  wait ${pid[$who]}; echo "$who exit code $?" | tee "$out/$who/exit.txt"; kill -INT ${rec[$who]} 2>/dev/null; wait ${rec[$who]} 2>/dev/null
  ffmpeg -loglevel error -y -i /tmp/$who.mkv -vf "setpts=PTS/20,fps=10" -c:v libx264 -crf 30 -preset veryfast -pix_fmt yuv420p "$out/$who/timelapse.mp4" < /dev/null || true
  gzip -k9 "$out/$who/Player.log" 2>/dev/null; [ "$(stat -c %s "$out/$who/Player.log" 2>/dev/null || echo 0)" -gt 3000000 ] && { tail -c 1500000 "$out/$who/Player.log" > "$out/$who/Player.tail.log"; rm "$out/$who/Player.log"; }
  [ -f "$out/$who/results.json" ] && python3 Tests/playtest/summary.py "$out/$who/results.json" 6 | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
done
[ -n "${COOP_LAG:-}" ] && { tc -s qdisc show dev lo | tee -a "$out/lag.txt"; sudo tc qdisc del dev lo root 2>/dev/null; }
mkdir -p "$out/exchange" && cp "$coop"/* "$out/exchange/" 2>/dev/null
exit 0
