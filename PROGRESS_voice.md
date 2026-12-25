# voice (mz-voice, feat/voices)
Done: VoiceLines + VoicePicker, Subtitles setting, 108 lines (Tools/voice/lines.py), 79 recorded (37 Egypt, 42 Najd, 1.5 MB); the other 29 show as text. Chosen and checked by machine only (Whisper large-v3-turbo mean character error 3 %, accent classifier): no native ear yet. Licences: Tools/voice/LICENCES.md. Samples: outputs "Mazraa voice Egypt.mp3", "Mazraa voice Najd.mp3".
Bake-off 51700085891: Egypt NAMAA-Egyptian (jim = g, qaf = hamza) beat VoxCPM2; Najd Fasee7 (97 % of letters back, qaf = g) beat NAMAA-Saudi (90 %).
Rebuild: REQUEST -> Voices workflow; SCORE -> Voices check; then `python3 Tools/voice/master.py 'DIR/*/scores_*.json' WAVDIR` and metas.py.
NEXT: native ear on the two samples; run 51729436333 still had 5 Najd shards going (more takes: rerun SCORE with it, then master.py); hear it in the real build (volume, distance, bubble).
