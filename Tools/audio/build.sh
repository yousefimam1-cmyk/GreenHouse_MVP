#!/bin/bash
# Renders every sound and piece, masters and encodes them into Assets/Resources (Music, Sounds). Needs python3 + numpy + scipy + ffmpeg.
set -e
cd "$(dirname "$0")"; W=${1:-/tmp/mazraa_audio}; R=../../Assets/Resources; mkdir -p $W/m $W/s $R/Music $R/Sounds
[ -n "$SKIP_RENDER" ] || { python3 score.py $W/m; python3 sfx.py $W/s; python3 machines.py $W/s; }
for f in $W/m/*.wav; do n=$(basename $f .wav); t=-20; case $n in sting*) t=-19;; esac
  I=$(ffmpeg -hide_banner -nostats -i $f -af ebur128 -f null - 2>&1 | sed -n '/Summary/,$p' | grep -oP 'I:\s*\K-?[\d.]+' | head -1)
  ffmpeg -v error -y -i $f -af "volume=$(python3 -c "print($t-($I))")dB,alimiter=limit=0.70:attack=4:release=120:level=0:asc=1" -ar 44100 -c:a libvorbis -q:a 5 -map_metadata -1 $R/Music/$n.ogg; done
for f in $W/s/*.wav; do ffmpeg -v error -y -i $f -c:a libvorbis -q:a 5 -map_metadata -1 $R/Sounds/$(basename $f .wav).ogg; done
python3 metas.py $R; python3 verify.py $W/m $R/Music; python3 verify_sfx.py $R/Sounds measured_sounds.json; python3 mix_check.py $R/Sounds $R/Music
