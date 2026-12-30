<h1 align="center">EdgeTime</h1>
<p align="center">A quiet clock for the corner of your Windows desktop.<br>
Year progress, Spotify playback, Discord call duration and Telegram unread counts.</p>
<p align="center"><strong>Windows 11 x64</strong> · C# / WPF · <a href="README.ru.md">По-русски</a></p>

<p align="center">
  <a href="https://github.com/s1r0vv/EdgeTime/releases/latest/download/EdgeTime.exe"><img src="https://img.shields.io/badge/Download-EdgeTime.exe-ecedea?style=for-the-badge&amp;labelColor=252525" alt="Download EdgeTime.exe for Windows 11 x64"></a>
</p>
<p align="center">
  <a href="https://github.com/s1r0vv/EdgeTime/releases/latest"><img src="https://img.shields.io/github/v/release/s1r0vv/EdgeTime?label=Release&amp;labelColor=303030&amp;color=595959" alt="Release"></a>
  <a href="https://github.com/s1r0vv/EdgeTime/releases"><img src="https://img.shields.io/github/downloads/s1r0vv/EdgeTime/total?label=Downloads&amp;labelColor=303030&amp;color=595959" alt="Downloads"></a>
</p>

<p align="center">
  <img src="docs/preview-en.png" width="330" alt="EdgeTime clock with a year dial, Spotify progress, a Discord timer, participants and a Telegram count"><br>
  <sub>Fictional contacts, participants and track. Available in English and Russian.</sub>
</p>

EdgeTime sits above your windows and fades away when the pointer approaches. Clicks pass through the widget except for the arrow. It starts on a secondary display when available.

## Get started

1. [Download EdgeTime.exe](https://github.com/s1r0vv/EdgeTime/releases/latest/download/EdgeTime.exe) to a folder where you plan to keep it. No installation is required.
2. Run the file. The published build is unsigned.
3. Right-click the clock icon in the system tray to choose a monitor, configure Discord, Telegram and Spotify, or enable start at sign-in.

**Updating EdgeTime** — Exit EdgeTime from the tray, replace the executable in the same folder and launch it again. Your settings and startup shortcut stay in place. Discord and participant names are enabled by default.

## Clock only

<p align="center"><img src="docs/compact.png" width="144" alt="Compact clock with an expand arrow"></p>

Click the up arrow in the top-right corner to leave just the time. Click the down arrow to bring everything back. You can also toggle **Clock only** from the tray. EdgeTime remembers your choice after a restart.

The clock fades when you point at it. The arrow stays visible a little longer so you can reach it. If the widget has already faded out, move the pointer away and approach from above or from the right. Enabled integrations keep updating in the background.

## Language

Right-click the clock icon in the system tray and choose **Язык / Language → English** or **Русский**. The widget switches immediately and remembers your choice. The clock stays in 24-hour format. Contact names and track titles stay as supplied by the apps.

## Build from source

On Windows 11 x64, open PowerShell in the project folder and run

```powershell
.\Build.ps1
.\EdgeTime.exe
```

The build uses the .NET Framework compiler, WPF and Windows metadata installed on the machine. It downloads no packages. The resulting executable is unsigned.

Run `.\Build.ps1 -Test` to check the parsers, clock, calendar and privacy modes with synthetic data. This does not open your desktop apps.

## Discord

Join a voice channel in Discord Desktop. EdgeTime shows the elapsed time and up to five other participants. For just the timer, uncheck **Show participants** in the tray. **Check Discord** shows the connection status without listing names.

- The timer advances once per second from the moment EdgeTime detects a connection. Restarting EdgeTime or switching detected channels resets it. Time before detection is unknown.
- Leave the active channel or call view open and minimize with **−**. Discord may delay changes while minimized or stop exposing data in the tray. EdgeTime hides the timer after eight seconds without connection data.
- Names depend on the visible list and may be incomplete. Nicknames and duplicate names can cause mistakes. Direct calls are experimental.

## Telegram

Keep the regular chat list open in Telegram Desktop and minimize the window with **−**. The widget checks every three seconds and shows up to five unread personal chats. When Telegram is in the foreground, the widget hides this section.

- **Red** means EdgeTime found an unread personal conversation in the latest scan.
- **White** means no personal conversation was confirmed. When Telegram is hidden in the tray, only the total may be available.
- The total comes from the window title. Telegram settings determine what it counts. The visible list, selected folder, client version and interface language affect detection. The parser recognizes Russian and English labels.

## Spotify

EdgeTime reads playback information through Windows media sessions. Artwork and progress depend on what the player supplies. If the session is unavailable, the widget tries to read the artist and track from the Spotify window title.

## Privacy

All three integrations are enabled by default and can be turned off separately in the tray. EdgeTime uses local Windows interfaces. It has no account login, direct network requests or analytics. Track titles and contact names may be visible during screen sharing.

Discord connection details and optional participant names come from Windows UI Automation. Timer-only mode skips participant names and the call link label. Without a channel ID, a channel switch may go undetected in that mode. EdgeTime does not record audio, monitor hotkeys or save call history.

| Telegram mode | What EdgeTime reads |
| --- | --- |
| Count and names | Window title and accessible chat rows |
| Color count without names | The same rows, with names hidden on screen |
| Title only | Window title, without scanning the chat list |

Windows UI Automation may include a message preview in a chat row. EdgeTime processes the row in memory to extract the display name and count. It does not write chats, playback history or album art to disk. To avoid reading chat rows, select **Telegram counter → Window title only (skip chat list)** or disable Telegram in the tray menu.

Preferences are stored in `%APPDATA%\EdgeTime\preferences.txt`. Enabling start at sign-in creates a shortcut in the current user's Startup folder. Disable it before moving or removing the executable.

[Discord reader](DiscordReader.cs) · [Telegram reader](ChatRows.cs) · [Spotify reader](Music.cs) · [Local storage](Settings.cs)
