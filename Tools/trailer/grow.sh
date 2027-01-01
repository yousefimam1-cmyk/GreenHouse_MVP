# growth stages dissolve into each other: $1 dir
f=/tmp/film/$1/clip_f_grow.mp4; [ -f ${f%/*}/f_grow_orig.mp4 ] || cp $f ${f%/*}/f_grow_orig.mp4
python3 -I /tmp/film/flow.py ${f%/*}/f_grow_orig.mp4 | tee /tmp/film/gr.txt
ffmpeg -v error -y -i ${f%/*}/f_grow_orig.mp4 -filter_complex "split=4[a][b][c][d];[a]trim=end_frame=52,setpts=PTS-STARTPTS[a1];[b]trim=start_frame=52:end_frame=112,setpts=PTS-STARTPTS[b1];[c]trim=start_frame=112:end_frame=162,setpts=PTS-STARTPTS[c1];[d]trim=start_frame=162,setpts=PTS-STARTPTS[d1];[a1][b1]xfade=fade:duration=0.2:offset=0.6667[x];[x][c1]xfade=fade:duration=0.2:offset=1.4667[y];[y][d1]xfade=fade:duration=0.2:offset=2.1[z]" -map "[z]" -r 60 -c:v libx264 -crf 12 -preset fast $f
python3 -I /tmp/film/flow.py $f
