# GPT Girl Desktop Pet

[简体中文](README.zh-CN.md) · [Download for Windows](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest)

An animated Windows desktop pet with a shortcut menu and a sign that shows the time, network speed, CPU load, and memory use.

![GPT Girl reacts to a hover, opens the shortcut menu, and lifts a live system sign](docs/media/demo.gif)

The demo uses sample system readings.

## Install or run

1. Download `GPT-Girl-Desktop-Pet-v1.0.0-win.zip` from [Releases](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest) and extract it.
2. Open `GPT-Girl-Desktop-Pet.exe` to run it directly, or double-click `Install.cmd` to install it for your Windows account and add **GPT Girl Desktop Pet** to the Start menu.
3. Look for the pet near the bottom-right corner. Drag it anywhere on the desktop.

Use Windows 11 or Windows 10 22H2 with [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-and-server). To update an installed copy, exit the pet from its menu, extract the newer release, and run `Install.cmd` again. Settings are kept in `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl\Settings.xml`.

## Controls

| Action | Result |
| --- | --- |
| Single-click | Opens the menu with a spring animation. The pet holds a goofy expression until the menu closes. |
| Double-click | Raises the sign overhead. It holds for 3 seconds by default, then lowers smoothly. |
| Hover over the hair tuft, a wing, the tail, or the legs | Sways the tuft, prepares for takeoff, swishes the tail, or hops. |
| Hover over either side of the head | Looks toward the pointer and returns to center when you leave. |
| Drag left or right | Runs in the direction of the drag. |

## Set up the pet

- **Language.** Open **Pet settings**, choose **English** or **简体中文**, then click **Save**. On first launch, the app follows the Windows display language when it is Chinese and otherwise uses English.
- **Shortcuts.** Use **Add website** or **Add app**. To add an app, select an installed Windows app or browse for its executable or shortcut. Apps have their Windows icons. Select a row and use **Move up** or **Move down**, then save to apply the menu order. Codex, Edge, WeChat, and WPS are available when installed and appear in the pet menu after you add them.
- **Appearance.** Use **Pet size** and **Transparency** to preview the pet before saving. The menu also has controls for always-on-top and hover animations.
- **Sign.** Open **Pet settings → Sign settings**. Set the hold time from 1 to 60 seconds, turn individual fields on or off, and choose how each appears. The sign supports time, date, weekday, upload and download rates, CPU utilization, and physical memory use. Change the font, font size, text color and opacity, and sign shape, color, pattern, and opacity. Click **OK**, then **Save**.

The sign reads local Windows counters. Network rates are sampled from active adapters, preferring those with a default gateway when available. The sign can be used without an account. Website and app shortcuts open their respective destinations.

[Sign settings screenshot](docs/media/sign-settings-en.png) · [Example live sign](docs/media/sign-en.png)

## Build from source

Run this from the repository root in Windows PowerShell 5.1. The build uses the Windows .NET Framework C# compiler and the included animation assets.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

The output is `GPT-Girl-Desktop-Pet.exe`. The source PNGs are included under `art/`. The Python `Prepare*.py` scripts are for regenerating derived artwork and are optional for building or using the app.

## Credits

The character is adapted from [weit0529/gpt-pet](https://github.com/weit0529/gpt-pet). See [artwork credits and preparation](ARTWORK.md) and the included [MIT artwork license](LICENSE-Artwork.txt). GPT Girl Desktop Pet is a community project.
