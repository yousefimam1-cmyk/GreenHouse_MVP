#!/bin/bash
# Quick animal tests without the rest of the game: herd logic and gaits (AnimalTests.Pure). About 1 minute.
set -e
cd "$(dirname "$0")"; A=../../Assets/Scripts/Life/Animals
mcs -langversion:Latest -define:ANIMALS_ONLY -nowarn:0169,0414,0649,0067,0618,0108,0114,0660,0661,0219,0168 -r:Newtonsoft.Json.dll -out:/tmp/an/animals.exe AnimalTests.cs FakeAnimals.cs $A/HerdSim.cs $A/AnimalPoser.cs $A/AnimalSpecies.cs FakeUnity.cs FakePkg.cs FakeLook.cs FakeHdrp.cs FakeParity.cs FakePerf.cs
cp -u Newtonsoft.Json.dll /tmp/an/; mono /tmp/an/animals.exe ../../Assets/Resources
