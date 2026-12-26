# Project Albion for Sea Power

Buildable source for the eleven Project Albion helpers in the Conqueror steering hotfix. Each directory under src builds one DLL. SHA256SUMS.txt identifies the matching DLLs in the game package.

ProjectAlbionDamage 1.0.1 checks visual damage at spawn and again after initialization. Use the matching vessel definitions, which hide damage meshes by default.

ProjectAlbion 1.2.1 limits the roll from steering to 8 degrees either way on Conqueror-class ships. Waves and flooding can add to that angle. Sinking and capsize use native motion. Disable the separate Conqueror roll test. The limiter is built into ProjectAlbion.dll.

## Building on Windows

Use PowerShell, the .NET SDK 8.0.400, your Sea Power installation with its BepInEx core libraries, and the [Keel Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3835527459). From this directory, set the two paths to your local Steam library.

```powershell
$steamApps = 'D:\SteamLibrary\steamapps'
$game = Join-Path $steamApps 'common\Sea Power'
$keel = Join-Path $steamApps 'workshop\content\1286220\3835527459\lib\AnchorChain.keel.bin'
.\build.ps1 -GameRoot $game -KeelLibrary $keel
```

Keel supplies the compatible AnchorChain API under that filename. The build only reads the dependencies. The output goes into `artifacts`. Add `-Module ProjectAlbionCorvette` for a single helper. Use a fresh output directory for each release.

The default compiler is deterministic. Compare the results to SHA256SUMS.txt in this directory using the listed toolchain and identical local dependency versions. The legacy switch is for development comparisons only.

## Helper responsibilities

| Assembly | Responsibility |
| --- | --- |
| AlbionBattleshipTrials | Pendragon visuals and recoil. The published assembly retains its early name. |
| ProjectAlbion | Entry point, Conqueror visuals and steering, Monarch optional aircraft selection, shared aircraft preload, engagement defaults, sonar, missile flight and datalink |
| ProjectAlbionCaliburnGuidance | Caliburn seeker and target selection |
| ProjectAlbionCaliburnSurfaceFix | Caliburn surface approach waypoints |
| ProjectAlbionCorvette | Swift ship effects, tow handling |
| ProjectAlbionDestroyer | Tempest ship effects, hangar |
| ProjectAlbionEndeavour | Endeavour tow handling, hangar and Arbalest visuals |
| ProjectAlbionFleetCarrier | Monarch carrier, lift and deck operations |
| ProjectAlbionFleetDetail | Distance-dependent visual detail |
| ProjectAlbionSensorCards | Sensor registration and display cards |
| ProjectAlbionDamage | Single fleet dispatcher, shared damage rules, six rooms per class, wrecks and weapon or sensor swaps |

The two BepInEx components inside ProjectAlbion load through its entry point. Avoid installing standalone copies alongside these helpers. The subfolders represent one matched release set.

