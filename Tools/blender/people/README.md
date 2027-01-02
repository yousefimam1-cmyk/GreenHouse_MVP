# People pipeline
Needs python with numpy, scipy, scikit-image, pillow, bpy, and gcc. `bash fetch.sh DIR` gets the CC0 sources, then:

    export MH_DATA=DIR/mh/makehuman/data MH_SYS=DIR/sys UAL=DIR/ual/glTF/AnimationLibrary_Godot_Standard.gltf WORK=DIR/work FAST_SO=DIR/work/fast.so
    for s in garments parts textures write; do python3 make.py $s; done     # about 3 minutes on one core

mh.py bodies and fitting, rig.py shared rest pose and skinning, anim.py clips, cloth.py garments (cloth simulation in fast.c), build.py LODs, atlases, bodies, file,
sheet.py reads people.bytes like the game and view.py draws preview sheets.
New face: a line in build.py BODIES. New clothing: a garment in make.py, a line in LOD and PARTS, a rectangle in make.py R; then use its part name in PersonLook.cs.

jog.py writes the clips run and sprint (upright jog for robes) into people.bytes; run it after make.py write.

robe.py (skirt bones, weights, folds and normals) and robe_tex.py (cloth atlas) run last: robes hang and move without black streaks.
