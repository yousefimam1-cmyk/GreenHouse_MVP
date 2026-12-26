#!/bin/bash
# inspect.sh <apk> <outdir>: size, package, version, permissions, ABIs, signature. Fails on anything the test APK must not have.
set -eu   # no pipefail: "| head" and "| grep -q" close the pipe early and would fail the check at random
apk=$1; out=$2; mkdir -p "$out"
bt=$(ls -d "${ANDROID_HOME:-/usr/local/lib/android/sdk}"/build-tools/* | sort -V | tail -1)
r=$out/apk.txt
{
  echo "size: $(stat -c %s "$apk") bytes ($(( $(stat -c %s "$apk") / 1048576 )) MB)"; sha256sum "$apk"
  "$bt/aapt2" dump badging "$apk" | grep -vE '^application-label-|^  *uses-(gl|implied)' 
  echo "--- libraries"; unzip -lv "$apk" | grep '\.so$' || true
  echo "--- biggest files"; unzip -lv "$apk" | sort -k1 -n -r | head -25
  echo "--- signature"; "$bt/apksigner" verify --print-certs --verbose "$apk" | grep -iE 'verif|DN' || true
} | tee "$r"
"$bt/aapt2" dump xmltree --file AndroidManifest.xml "$apk" > "$out/manifest.txt"
bad=0
abis=$(unzip -l "$apk" | grep -oE 'lib/[^/]+/' | sort -u | tr '\n' ' ')
[ "$abis" = "lib/arm64-v8a/ " ] || { echo "::error::ABIs: $abis"; bad=1; }
for l in libil2cpp libunity; do unzip -l "$apk" | grep -q "lib/arm64-v8a/$l.so" || { echo "::error::$l.so missing"; bad=1; }; done
extra=$(grep -oE "^uses-permission: name='[^']+'" "$r" | cut -d"'" -f2 | grep -vE '^android\.permission\.(INTERNET|ACCESS_NETWORK_STATE)$|DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION$' || true)
[ -z "$extra" ] || { echo "::error::extra permissions: $extra"; bad=1; }
[ "$(stat -c %s "$apk")" -lt 524288000 ] || { echo "::error::over 500 MB"; bad=1; }
exit $bad
