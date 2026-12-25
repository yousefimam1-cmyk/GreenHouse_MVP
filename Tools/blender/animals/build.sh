#!/bin/bash
# build.sh <ids>: sculpt, paint, pose (the game's AnimalPoser under mono) and export animals to Assets/Resources/Models/Animals.
set -e
cd "$(dirname "$0")"; H=../../../Tests/Headless; A=../../../Assets/Scripts/Life/Animals; mkdir -p /tmp/an
if [ "$1" != "-export" ]; then python3 bake.py mesh "$@"; else shift; fi
[ -f $H/Newtonsoft.Json.dll ] || { curl -sSL -o /tmp/an/nj.zip https://www.nuget.org/api/v2/package/Newtonsoft.Json/13.0.3 && unzip -q -o -j /tmp/an/nj.zip lib/net45/Newtonsoft.Json.dll -d $H; }
cp -u $H/Newtonsoft.Json.dll /tmp/an/
mcs -langversion:Latest -nowarn:0169,0414,0649,0067,0618,0108,0114,0660,0661,0219,0168 -r:/tmp/an/Newtonsoft.Json.dll -r:System.Core -main:PoseDump -out:/tmp/an/PoseDump.exe PoseDump.cs $A/AnimalPoser.cs $A/AnimalSpecies.cs $H/FakeUnity.cs $H/FakePkg.cs $H/FakeLook.cs $H/FakeHdrp.cs $H/FakeParity.cs $H/FakePerf.cs $H/FakeAnimals.cs
mono /tmp/an/PoseDump.exe /tmp/an "$@"
python3 bake.py export "$@"
