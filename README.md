# GPT Girl Desktop Pet

[简体中文](README.zh-CN.md) · [Download for Windows](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest)

An animated Windows desktop pet with shortcuts, a live system sign, ChatGPT Temporary Chat, alarms and countdowns, and Gmail and IHEP mail reminders.

![GPT Girl reacts to a hover, opens the shortcut menu, and lifts a live system sign](docs/media/demo.gif)

The demo uses sample system readings.

## Install or run

1. Download `GPT-Girl-Desktop-Pet-vX.Y.Z-win.zip` from [Releases](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest) and extract it.
2. Open `GPT-Girl-Desktop-Pet.exe` to run it directly, or double-click `Install.cmd` to install it for your Windows account and add **GPT Girl Desktop Pet** to the Start menu.
3. Look for the pet near the bottom-right corner. Drag it anywhere on the desktop.

Use Windows 11 or Windows 10 22H2 with [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-and-server). Settings and reminders are stored in `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl`.

## In-app updates

1. Open **Pet settings → Software updates → Check for updates**.
2. If a newer release is available, select **Update now**. The pet downloads the Windows release, verifies its SHA-256 checksum, replaces the program files, and restarts. Your settings, shortcuts, and reminders carry over.

In-app updates are available starting with v1.5.1. To upgrade an installation from v1.5.0 or earlier, run `Install.cmd` from the extracted v1.5.1 Windows ZIP once. For a portable copy, run the v1.5.1 executable from the extracted ZIP.

## System tray

Use **Hide to tray** in the pet menu to keep it running in the background. Look for **GPT Girl Desktop Pet** in the Windows notification area by the clock. If Windows puts the icon in the overflow, open the **↑** button. Left-click the tray icon to show or hide the pet, or right-click it to show, hide, or quit. Opening the app again from Start brings the running pet back.

Alarms, local tasks, mail, and ChatGPT scheduled-task alerts continue working while the pet is hidden. Click a Windows notification to open the relevant reminder, mail menu, or task conversation. Windows notification settings control whether a banner appears.

## Controls

| Action | Result |
| --- | --- |
| Single-click | Opens the menu with a spring animation. The pet holds the selected expression until the menu closes. |
| Double-click | Raises the sign overhead. It holds for 3 seconds by default, then lowers smoothly. |
| Hover over the hair tuft, a wing, the tail, or the legs | Sways the tuft, prepares for takeoff, swishes the tail, or hops. |
| Hover over either side of the head | Looks toward the pointer and returns to center when you leave. |
| Drag left or right | Runs in the direction of the drag. |
| Drag at least half of the pet past a screen edge and release | Tucks away at the top, bottom, left, or right edge. She crouches at the bottom, steps over either side with one hand braced, or hangs from the top with both hands before pulling herself up. Hover over her head to bring her out briefly. She returns to the same spot when you move away or finish using a menu or board. Dragging her lets you choose a new spot. |

## Set up the pet

- **Language.** Open **Pet settings**, choose **English** or **简体中文**, then click **Save**. On first launch, the app follows the Windows display language when it is Chinese and otherwise uses English.
- **Shortcuts.** Use **Add website** or **Add app**. To add an app, select an installed Windows app or browse for its executable or shortcut. Apps have their Windows icons. Select a row and use **Move up** or **Move down**, then save to apply the menu order. Codex, Edge, WeChat, and WPS are available when installed and appear in the pet menu after you add them.
- **Appearance.** Set size, transparency, and the click expression in **Pet settings**. The click expression can be **Silly Dragon** or **Dazed and Drooling**. The menu also has controls for always-on-top and hover animations.
- **Click menu.** In **Pet settings → Menu Style**, choose a compact list, fan, or two-column cards and one of five color themes. Choose the fan side and button size, and set the default and individual item shapes. The fan arranges all entries on one page. [Side fan example](docs/media/menu-side-fan.png) · [Menu themes](docs/media/menu-styles.png)
- **Sign.** Open **Pet settings → Sign settings**. Set the hold time from 1 to 60 seconds, turn individual fields on or off, and choose how each appears. The sign supports time, date, weekday, upload and download rates, CPU utilization, and physical memory use. Change the font, font size, text color and opacity, and sign shape, color, pattern, and opacity. Click **OK**, then **Save**.

The sign reads local Windows counters. Network rates are sampled from active adapters, preferring those with a default gateway when available. The sign can be used without an account. Website and app shortcuts open their respective destinations.

[Sign settings screenshot](docs/media/sign-settings-en.png) · [Example live sign](docs/media/sign-en.png)

## ChatGPT on the sign

Single-click the pet and choose **Temporary Chat** to raise an interactive ChatGPT window. For first-time setup, choose **Sign in to ChatGPT** and sign in on the official page, then reopen **Temporary Chat**. The sign uses Chrome or Microsoft Edge and keeps its browser profile on your PC.

| Menu item | How to use it |
| --- | --- |
| **Ask GPT with a screenshot** (`Ctrl+Alt+S`) | Drag to select part of the desktop and confirm the preview. |
| **Ask GPT with copied text** (`Ctrl+Alt+G`) | Copy text first, then choose **Ask**, **Translate**, **Explain**, or **Polish** and review the prompt. |

After confirming either preview, press `Ctrl+V` in the Temporary Chat message box and send when ready. The pet reads the text clipboard only when you invoke the text action.

## Alarms, tasks, and countdowns

Open **Alarms and tasks** from the pet menu. Add an alarm or a task and choose a date, time, and repeat schedule. Alarms and tasks can run once, daily, on weekdays, or weekly. A task can include a meeting link that you can open directly from the reminder sign.

Add a countdown by entering its duration. You can repeat it, pause or resume it, add five minutes, or raise a sign showing the remaining time. When an alert is due, the pet plays a sound, holds a clock in one hand, points to it with the other, and shows the alert text and time on the sign. If a chat is open, a brief notification appears first.

[Example reminder sign](docs/media/reminder-zh.png)

## Mail reminders

1. Install [Thunderbird](https://www.thunderbird.net/en-US/desktop/) and add your accounts. For Gmail use Google sign-in with OAuth2. For IHEP use IMAP with SSL/TLS, following your institute’s account settings. [Gmail setup](https://support.google.com/mail/answer/7126229) · [IHEP mail settings](https://ihep.cas.cn/jg/yjbm/jszx/yhfw/lfry/202105/t20210520_6035395.html)
2. Open the `Mail` folder in the extracted ZIP or under the installed pet folder and run `Enable-MailReminders.cmd`. In Thunderbird, go to **Add-ons and Themes → gear menu → Install Add-on From File** and select `GPT-Girl-Mail-Reminders.xpi`. [Thunderbird add-on installation](https://support.mozilla.org/en-US/kb/installing-addon-thunderbird)
3. Keep both apps running. For faster delivery, enable immediate server notifications in Thunderbird’s IMAP server settings if the server supports them. [Thunderbird server settings](https://support.mozilla.org/en-US/kb/configuration-options-accounts)

The pet waves an envelope for new unread inbox mail from Gmail and IHEP, then keeps a clickable envelope by its side until you open the mail. Click the envelope, then **Open message** to open that email in Thunderbird. The add-on passes message IDs and account labels to the pet over a local connection. Thunderbird handles message content and login.

[Envelope animation pose](docs/media/mail-zh.png) · [Mail reminder menu](docs/media/mail-menu-zh.png)

## ChatGPT scheduled-task alerts

When a ChatGPT task has a new result, the pet raises and waves a speech bubble. Click the bubble to open the corresponding conversation in the browser that received the push. When the push provides no recognized conversation link, the pet opens the task list.

1. After running `Install.cmd`, open `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl\Browser` and run `Enable-ChatGPT-Tasks.cmd` to register the local bridge. If you run the pet directly from the extracted ZIP, use its `browser` folder.
2. In the Edge or Chrome browser profile where you use ChatGPT, open `edge://extensions` or `chrome://extensions`. Turn on **Developer mode**, select **Load unpacked**, and choose the `chatgpt-tasks` subfolder.
3. Sign in to ChatGPT on the web, enable task push alerts under **Settings → Notifications → Tasks**, and allow site notifications in the browser. Keep a ChatGPT tab open and leave the pet running. Use the extension icon to check its connection. [OpenAI task notification instructions](https://help.openai.com/en/articles/10291617-scheduled-tasks-in-chatgpt)

The extension filters ChatGPT web pushes locally. It sends only a notification ID and a link to the pet. If the browser puts the ChatGPT tab to sleep, reopen it to resume listening.

[Task alert animation screenshot](docs/media/chatgpt-tasks.png)

## Sync across Windows devices

Install [GitHub CLI](https://cli.github.com/) for Windows. Open **GitHub Sync** from the pet menu and sign in with the same GitHub account on each PC. The pet stores its shared settings, website shortcuts, and reminders in a private `gpt-girl-desktop-pet-sync` repository owned by that account. App shortcuts and their paths are stored locally on each PC. You can enable automatic sync or choose **Sync now** in the sync window.

## Build from source

Run this from the repository root in Windows PowerShell 5.1. The build uses the Windows .NET Framework C# compiler and the included animation assets.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

The build creates `GPT-Girl-Desktop-Pet.exe` and `mail/GPT-Girl-Mail-Reminders.xpi`. The source PNGs are included under `art/`. The Python `Prepare*.py` scripts are for regenerating derived artwork and are optional for building or using the app.

## Credits

The character is adapted from [weit0529/gpt-pet](https://github.com/weit0529/gpt-pet). See [artwork credits and preparation](ARTWORK.md) and the included [MIT artwork license](LICENSE-Artwork.txt). GPT Girl Desktop Pet is a community project.
