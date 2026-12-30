# Ofir Multi Roblox

A small Windows app that lets you run several Roblox clients at once, each on a different account.

![The main window](docs/window.png)

## Download

Get [Ofir-Multi-Roblox.exe](https://github.com/avshalom1212/ofir-multi-roblox/releases/latest/download/Ofir-Multi-Roblox.exe) and open it. It needs 64-bit Windows and nothing else.

Windows may warn about an unknown publisher because the app isn't signed. GitHub builds each download from the code here, and every [release](https://github.com/avshalom1212/ofir-multi-roblox/releases) lists a SHA-256 checksum.

## How it works

- Roblox normally allows one client at a time. The app holds the system lock Roblox uses for that, so more clients can open.
- Each account gets its own browser profile. Open its browser, sign in once, then press Play on any game.
- The app never reads passwords or login cookies, and it doesn't change Roblox's files.

If Roblox is already open when you start the app, close it once so the app can take the lock.

## Before you use it

This project isn't made or approved by Roblox, and running several clients may break its rules. Use it at your own risk.

## Build it

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o app
```

Run the tests with `dotnet test tests`.

## License

[MIT](LICENSE)
