#!/bin/bash
# smoke.sh <apk> <outdir>: install and start the APK on the running emulator, take pictures, fail on a crash.
apk=$1; out=$2; mkdir -p "$out"; pkg=com.almadarek.mazraa
adb wait-for-device
echo "abis: $(adb shell getprop ro.product.cpu.abilist)  android: $(adb shell getprop ro.build.version.release)" | tee "$out/smoke.txt"
adb shell settings put secure immersive_mode_confirmations confirmed; adb shell settings put global hide_error_dialogs 0
adb logcat -G 16M; adb logcat -c
timeout 600 adb install -r -g "$apk" 2>&1 | tee -a "$out/smoke.txt"
adb shell pm path $pkg | grep -q package: || { echo "::error::not installed"; exit 1; }
act=$(adb shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER $pkg | tail -1 | tr -d '\r')
echo "start $act" | tee -a "$out/smoke.txt"
sleep 90   # a fresh emulator is busy with itself; a "not responding" here says nothing about the game
timeout 120 adb shell am start -W -n "$act" ${SMOKE_ARGS:+-e unity "$SMOKE_ARGS"} 2>&1 | tee -a "$out/smoke.txt"
alive=1
for i in $(seq 1 34); do
  sleep 20
  pid=$(adb shell pidof $pkg | tr -d '\r')
  echo "$((i*20)) s: pid ${pid:-GONE}" | tee -a "$out/smoke.txt"
  [ -n "$pid" ] || { alive=0; break; }
  echo "shot $i $(adb shell date +%H:%M:%S)" >> "$out/smoke.txt"
  case $i in 2|6|7|8|9|10|11|12|13|14|15|16|17|18|19|20|21|22|23|24|25|26|27|28|29|30|31|32|33|34) timeout 60 adb exec-out screencap -p > "$out/s$(printf %03d $((i*20))).png";; esac
  # title: tap; then Career, first slot, Campaign, first map and what follows: always the first row (screen 2400 x 1080, long presses: few
  # frames a second). Extra presses in the farm only touch the look area.
  case $i in 5) adb shell input swipe 700 700 701 701 900;; 6) adb shell input swipe 2200 200 2201 201 900;; 7) adb shell input swipe 2000 300 2001 301 900;; 8|10) adb shell input swipe 2000 700 2001 701 900;; 9) if [ "$SMOKE_ID" = b ]; then adb shell input swipe 800 600 801 601 900; else adb shell input swipe 2000 700 2001 701 900; fi;; 11) adb shell input swipe 2000 300 2001 301 900;; 12) adb shell input swipe 2000 420 2001 421 900;; esac
  # in the farm: walk forward with the left stick, then look right with the other thumb
  case $i in 22|23|25) adb shell input swipe 500 890 500 740 8000;; 27|30) adb shell input swipe 1400 500 1900 500 1500;; esac
done
adb shell 'cat /data/anr/* 2>/dev/null' | head -200 > "$out/anr.txt"
adb shell dumpsys meminfo $pkg > "$out/meminfo.txt" 2>&1
adb logcat -d > "$out/logcat.txt"
grep -E ' (Unity|CRASH|DEBUG|AndroidRuntime|ActivityManager|ActivityTaskManager|libc)( |:)' "$out/logcat.txt" | grep -vE 'broadcast|Start proc' > "$out/unity.txt"
grep -E 'Unity' "$out/unity.txt" | head -60
echo "--- errors"; grep -E ' [EF] ' "$out/unity.txt" | cut -c1-240 | sort -k6 | uniq -c -f5 | sort -rn | head -40
[ $alive = 1 ] || { echo "::error::the game process ended"; exit 1; }
