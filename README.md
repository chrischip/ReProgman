# ReProgman - Remember Progman?

A clone of the Windows 3.1 Program Manager (progman.exe), written for everyone who misses it.

<img src="docs/assets/screenshot-en.png">

The UI follows the display language of the OS — here it is on a Japanese Windows 11:

<img src="docs/assets/screenshot-ja.png">

ReProgman also runs on macOS:

<img src="docs/assets/screenshot-ja-macos.png">

## Requirements
- Windows 11 (x64, Arm)
- macOS (Apple Silicon)
- Linux (x64; build from source, see below)

## Install & Run
Download the executable from Releases and run it.

The macOS build is not notarized, so its extended attributes have to be removed first:

```
xattr -cr ReProgman.app
```

## Build & Debug

Building and running needs the .NET SDK 10.0+.

```csharp
dotnet run --project src/ReProgman
```

On Linux there is no prebuilt release yet. Publish a framework-dependent build and
run it (launching items needs `gio`, which ships with GLib):

```
dotnet publish src/ReProgman -c Release -r linux-x64 --self-contained false -p:PublishAot=false -o ~/.local/share/reprogman
~/.local/share/reprogman/ReProgman
```

## License

MIT License
