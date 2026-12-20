# Building from source

## Tools and dependencies

- Visual Studio 2022 with MSVC v143 C++ tools and a Windows SDK.
- .NET Framework 4.8 targeting pack.
- Your own installation of The Coin Game and MelonLoader 0.7.3.
- [Khronos OpenXR SDK](https://github.com/KhronosGroup/OpenXR-SDK), including
  an x64 Release build of openxr_loader.lib. The packaged loader is 1.1.63.0.
- Unity 2022.3.62f3 plugin API headers from an appropriate Unity installation.

No proprietary game assemblies or Unity plugin headers are distributed here.

## Configure paths

Copy `Build.Local.props.example` to `Build.Local.props` at the repository root.
Edit the four paths to match your machine. The local file is ignored by Git.
`TheCoinGameDir` supplies MelonLoader and Unity reference assemblies;
`OpenXRSdkDir` supplies the include directory; `OpenXRLoaderLibDir` supplies
openxr_loader.lib; `UnityPluginApiDir` supplies IUnity*.h.

## Compile

Open `TheCoinGameVR.sln`, select **Release | x64**, and build. Alternatively,
use a Visual Studio developer command prompt:

```bat
msbuild TheCoinGameVR.sln /t:Build /p:Configuration=Release /p:Platform=x64 /m
```

The solution maps the managed project to Any CPU and the native project to x64.
The existing MSB3270 warning about the x64 MelonLoader reference is known;
the game itself runs x64. This publication copy preserves that tested mapping.

Outputs:
- `TheCoinGameVR/bin/Release/TheCoinGameVR.dll`
- `x64/Release/TCGVR_OpenXR.dll`

Builds do not automatically install into the game.

## v0.0.92 build identity

The release contains the two tested Arcade Test C binaries. The startup log
identifies this build as Arcade Test C and MelonLoader reports 0.0.89.
Update the managed and native DLLs together.

- Managed SHA-256: `b3413d233ae85a74145711f769f2cb528606e8e6a18c3f6d9e756335f1f77c95`
- Native SHA-256: `9ac4fb291443834df5410b94c60e8170da0c75a25583243aa254383e4f415394`

The public source matches the tested development source and builds Release x64.
Source paths, PDB paths/compiler versions can change binary hashes across build
locations. Build success does not replace headset/physics/gameplay tests.

The motion implementation is derived from BamaSuperman's MIT-licensed project;
see [provenance](MOTION_PROVENANCE.md) before redistributing modifications.

## Focused checks

After configuring `Build.Local.props`, run `Tests/run-tests.ps1` in PowerShell.
Alternatively pass `-TheCoinGameDir` with your installation path. The checks use
your local game/Unity/Harmony assemblies; none are redistributed. They cover
input arming/handoff, stick gestures, item/card math, hand tilt and rewriting the
installed stock dragger's IL. They do not execute a Unity scene, physics or headset.
The legacy test compiler can warn about ReadOnlySpan/netstandard references;
the tested paths still execute. Runtime validation remains necessary.
