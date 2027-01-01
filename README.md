# COM3D2.ShortMenuVanillaDatabase
A completely standalone compliment to ShortMenuLoader(SML), SMVD replaces a function in unmanaged code that is responsible for partially loading menu files in arc files. The original is very slow, this one isn't.

# Highlights #

- Faster Cold Edit Mode Loads
- Minor Multi-threading
- Optimized Code
- Self Correcting Smart Cache
- Pairs perfectly with SML.
- BepinEx Only

# Technicals #

The `cm3d2.dll` has a small database that loads only the data in menu files needed to show you an icon, description, name etc, of a menu file in edit mode. This database is only concerned with loading menu files inside of arc files, but it's slow. Very slow... Taking up to 5 minutes sometimes to load everything. Until this database finishes loading, edit mode will stop and wait for it, effectively stopping you from entering edit mode for minutes at a time. This huge slow down was discovered with SML being so fast it has to wait for this database. That's why this is a complement to SML. You can use it standalone perfectly fine but you'll get the full speed buffs with SML.

You may be wondering, "but sometimes I can enter edit mode immediately!". That's because the database begins loading as soon as you hit the title screen and loads in the background. If you play for 5 minutes and then enter edit mode, you won't notice a difference. If you wait for 5 minutes in the title screen and then enter edit mode, it'll seem instant. But that's just because you gave the database time to finish. Furthermore, the database only needs to load once per game run. So once it's done loading, it's done loading until you restart your game.

# How it Works #

SMVD intercepts the calls for unmanaged code and instead redirects everything to SMVD, the `cm3d2.dll` is never called and this not only helps with marshalling overhead but puts a bit more code and control in the hands of modders, not to mention it being faster... The plugin then emulates what the unmanaged code seems to do, though we have no exact way of knowing since we can't see the unmanaged code, and provides the same output. As far as the game is concerned, it's asking for something and receiving the same product in exchange that it normally would. Maybe slightly different.

Here is a diagram that illustrates the relation of SMVD in the code stream.

![image](https://user-images.githubusercontent.com/29824718/129407793-a94a6395-9324-41fe-823d-9fc413d2da22.png)

On the very first load, SMVD will load all relevant arc files that contain menu files and will create it's database, this can take less than a minute on average. Once the database is complete, it saves a smart cache, very similar to the one in SML. Once the smart cache is built, database loads are nearly instant, less than 10 seconds in the worst cases.

## Installation and builds for 1.4.0

Choose one DLL for your game and place it in `BepInEx/plugins`. Remove the previous `COM3D2.ShortMenuVanillaDatabase.dll` when upgrading. Both editions use BepInEx 5.

| Game | Configuration | Release DLL under COM3D2.ShortMenuVanillaDatabase.Plugin/bin/Release |
| --- | --- | --- |
| COM3D2 2.x, Unity 5.6 | `COM3D2-Release` | `COM3D2/net35/COM3D2.ShortMenuVanillaDatabase.Plugin.dll` |
| COM3D2.5 3.x, Unity 2022.3 | `COM3D25_UNITY_2022-Release` | `COM3D25/net48/COM3D25.ShortMenuVanillaDatabase.Plugin.dll` |

Both editions need `CM3D2.Toolkit.Guest4168Branch.dll` in `BepInEx/plugins`. The game supplies Newtonsoft.Json. COM3D2 2.x also needs the .NET 3.5 Task Parallel Library in `BepInEx/plugins/System.Threading.dll`. ShortMenuLoader is optional.

The first analysis builds `BepInEx/cache/ShortMenuVanillaDatabase.arcs.v3.json`. The cache keeps candidates per archive, so removing an override can restore the lower-priority entry. Startup checks UTC timestamps and sizes, reindexes changes, and skips writing a clean cache.

Open `COM3D2.ShortMenuVanillaDatabase.Plugin.slnx` or run the following command from the repository root with the .NET 10 SDK or later. Set the game root properties to your own installations. Each edition also has a `-Debug` configuration. Plain `Release` builds both editions.

```powershell
dotnet build COM3D2.ShortMenuVanillaDatabase.Plugin.slnx -c Release -p:COM3D2Root="D:/Games/COM3D2" -p:COM3D25Root="D:/Games/COM3D2_5"
```
