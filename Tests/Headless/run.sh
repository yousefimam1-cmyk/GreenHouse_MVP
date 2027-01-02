#!/bin/bash
# Headless gameplay tests: compiles every game script against a small fake UnityEngine and plays the game logic.
# Needs mono (mcs) and Newtonsoft.Json.dll (nuget Newtonsoft.Json 13) next to this script.
set -e
cd "$(dirname "$0")"
[ -f Newtonsoft.Json.dll ] || { curl -sSL -o nj.nupkg https://www.nuget.org/api/v2/package/Newtonsoft.Json/13.0.3 && unzip -q -o -j nj.nupkg lib/net45/Newtonsoft.Json.dll -d . && rm nj.nupkg; }
mcs -langversion:Latest -nowarn:0169,0414,0649,0067,0618,0108,0114,0660,0661,0219,0168 -r:Newtonsoft.Json.dll -out:tests.exe \
  FakeUnity.cs FakePkg.cs FakeLook.cs FakeHdrp.cs FakeParity.cs FakePeople.cs PeopleTests.cs RipenTests.cs GameTests.cs FarmLifeTests.cs ComeBackTests.cs FrontEndTests.cs BumpTests.cs SolidTests.cs ../../Assets/Scripts/Testing/SladePlaytestSolidScan.cs LookTests.cs WorldTests.cs OnlineTests.cs CoopTests.cs FeelTests.cs QaTests.cs ParityTests.cs CoreTests.cs FarmCoreTests.cs FakePerf.cs PerfTests.cs PerfBudgetTests.cs PlantingTests.cs UxTests.cs AudioTests.cs HarvestTests.cs CropLoopTests.cs LoaderTests.cs TownTravelTests.cs BorrowTests.cs TutorialTests.cs VoiceTests.cs TalkTests.cs PlaythroughTests.cs DepthTests.cs FakeAnimals.cs AnimalTests.cs FakeWeather.cs WeatherTests.cs ReloadTests.cs CraftTests.cs FakeBuild.cs BuildingTests.cs FakeTouch.cs TouchTests.cs DriveTests.cs StoryTests.cs CareerTests.cs WorldMapTests.cs FarmYardTests.cs LayoutTests.cs ArabicTests.cs CleanUiTests.cs SponsorTests.cs RealismTests.cs FakeRide.cs RidingTests.cs CoplanarTests.cs SignTests.cs WaterTests.cs HomeTests.cs MissionTests.cs RoadsideTests.cs PartyTests.cs SmashTests.cs SaveTests.cs MoveTests.cs GrowTests.cs $(find ../../Assets/Scripts -name "*.cs")
[ -n "$MAZRAA_BUILD_ONLY" ] && exit 0
mono tests.exe ../../Assets/Resources
