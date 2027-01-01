#!/bin/bash
# CC0 scans the plant builders read (not in the repo): ambientCG leaf sheets, Poly Haven barks. Then: MZ_LEAFSRC=$1/leafsrc MZ_BARKSRC=$1/barksrc
set -e; mkdir -p "$1/leafsrc" "$1/barksrc"; cd "$1/leafsrc"
for i in LeafSet002 LeafSet003 LeafSet007 LeafSet010 LeafSet013 LeafSet014 LeafSet018 LeafSet022 LeafSet023 LeafSet024 Foliage001 Foliage002 Foliage005; do
  mkdir -p $i; curl -sL -o $i/a.zip "https://ambientcg.com/get?file=${i}_1K-JPG.zip"; unzip -qo $i/a.zip -d $i; rm $i/a.zip; done
cd ../barksrc
for a in bark_willow_02 bark_bluegum bark_platanus; do for m in diff:d nor_gl:n arm:arm; do
  curl -sL -o ${a}_${m#*:}.jpg "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/$a/${a}_${m%%:*}_1k.jpg"; done; done
