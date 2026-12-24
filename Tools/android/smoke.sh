#!/bin/bash
# smoke.sh <apk> <outdir>: install and start the APK on the running emulator, take pictures, fail on a crash.
apk=$1; out=$2; mkdir -p "$out"; pkg=com.almadarek.mazraa
adb wait-for-device
echo "abis: $(adb shell getprop ro.product.cpu.abilist)  android: $(adb shell getprop ro.build.version.release)" | tee "$out/smoke.txt"
adb shell settings put secure immersive_mode_confirmations confirmed; adb shell settings put global hide_error_dialogs 1
adb logcat -G 16M; adb logcat -c
timeout 600 adb install -r -g "$apk" 2>&1 | tee -a "$out/smoke.txt"
adb shell pm path $pkg | grep -q package: || { echo "::error::not installed"; exit 1; }
act=$(adb shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER $pkg | tail -1 | tr -d '\r')
echo "start $act" | tee -a "$out/smoke.txt"
timeout 120 adb shell am start -W -n "$act" 2>&1 | tee -a "$out/smoke.txt"
alive=1
for i in $(seq 1 24); do
  sleep 20
  pid=$(adb shell pidof $pkg | tr -d '\r')
  echo "$((i*20)) s: pid ${pid:-GONE}" | tee -a "$out/smoke.txt"
  [ -n "$pid" ] || { alive=0; break; }
  case $i in 2|5|7|8|10|12|14|15|17|20|22|24) timeout 60 adb exec-out screencap -p > "$out/s$(printf %03d $((i*20))).png";; esac
  # title: tap; then Career, the first slot and what follows it: always the first row (screen 2400 x 1080, long presses: few frames a second)
  case $i in 6|9|11|13) if [ $i = 6 ]; then y=700; else y=330; fi; adb shell input swipe 700 $y 701 $((y+1)) 900;; esac
  # in the farm: walk forward with the left stick, look right with the other thumb
  case $i in 18|19) adb shell input swipe 300 750 300 600 6000;; 21) adb shell input swipe 1500 500 1900 500 1500;; esac
done
adb shell 'cat /data/anr/* 2>/dev/null' | head -200 > "$out/anr.txt"
adb shell dumpsys meminfo $pkg > "$out/meminfo.txt" 2>&1
adb logcat -d > "$out/logcat.txt"
grep -E ' (Unity|CRASH|DEBUG|AndroidRuntime|ActivityManager|ActivityTaskManager|libc)( |:)' "$out/logcat.txt" | grep -vE 'broadcast|Start proc' > "$out/unity.txt"
grep -E 'Unity' "$out/unity.txt" | head -60
echo "--- errors"; grep -E ' [EF] ' "$out/unity.txt" | cut -c1-240 | sort -k6 | uniq -c -f5 | sort -rn | head -40
[ $alive = 1 ] || { echo "::error::the game process ended"; exit 1; }
