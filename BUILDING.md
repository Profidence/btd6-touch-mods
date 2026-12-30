# Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), and a `libs` folder at the top of this project with:

| In `libs/` | Where to get it |
| --- | --- |
| `Il2CppAssemblies/` | From a phone that has started the modded game once: `Internal storage/MelonLoader/com.ninjakiwi.bloonstd6/MelonLoader/Il2CppAssemblies` |
| `net6/` | `MelonLoader/net6` inside `lemon_data.zip` from the [patcher's Releases page](https://github.com/Profidence/btd6-android-modding/releases) |
| `Btd6ModHelper.dll` | [BTD Mod Helper's releases](https://github.com/gurrenm3/BTD-Mod-Helper/releases) |

`Il2CppAssemblies` is made from the game itself, so never publish it. Git is set to ignore the whole folder.

```sh
dotnet build -c Release CopyPasteTowers
dotnet build -c Release FasterForward
dotnet build -c Release InGameHeroSwitch
dotnet build -c Release TimeMachine
dotnet build -c Release UsefulUtilities
```

Each DLL ends up in its project's `bin/Release/net6.0`.
