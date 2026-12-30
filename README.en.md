# Live Split Pin

[简体中文](README.md) · English

**PinSplit** keeps [LiveSplit](https://livesplit.org/) visible while you play Hollow Knight on Windows. If the game covers your timer, PinSplit brings the timer back above the game without taking keyboard focus.

**[Download for Windows](https://github.com/Michae1o/Live-Split-Pin/releases/latest) · [Quick start](packaging/QuickStart.txt) · [Report an issue](https://github.com/Michae1o/Live-Split-Pin/issues)**

![PinSplit showing a sample Hollow Knight splits file](docs/en.png)

## Why not just use "Always On Top"?

For a lot of setups, that's honestly enough. I made PinSplit because on my single monitor, LiveSplit kept ending up behind Hollow Knight whenever the game took focus — Always On Top or not. Clicking the timer back steals keyboard focus from the game, which sucks mid-run.

PinSplit just keeps the timer above the game while the game is in the foreground, without taking focus. If you never run into this, you don't need it.

## Get started

Extract the Windows ZIP from Releases and run `PinSplit.exe`. You need Windows, .NET Framework 4.8 and a separate installation of LiveSplit for desktop. When upgrading, exit the previous helper first. You can leave LiveSplit open.

| Starting point | What to do |
| --- | --- |
| The picker opens in Chinese | Click **English** in the title bar, press **F2**, or right-click the tray icon. The language changes immediately and persists after restart. |
| LiveSplit is already open | Select the version marked with a green dot and click **Pin timer**. PinSplit reuses that window and preserves your current run. |
| LiveSplit is closed | Browse for your `.lss` splits file or drop it on the picker. Select a LiveSplit version, check **Launch timer if needed**, then click **Pin timer**. |

Switch to Hollow Knight. PinSplit adjusts the window order only while `hollow_knight.exe` is in the foreground.

## Using PinSplit

- **Splits** — Use **Recent** to find a file. Click the segment count to see the names. Changing the interface language preserves file names, segment names and game data.
- **Versions** — Copies of LiveSplit in different directories appear separately. If the selected version is already running, PinSplit reuses its window. Change an active run’s splits inside LiveSplit.
- **Layout** — PinSplit uses the local `.lsl` layout linked to the splits file when available. Override it in **Launch options**. Selecting another file clears the override.
- **Quick start** — Enable **Skip this window next time** to go straight to your timer. Hold **Shift** at startup to show the picker. It also opens if multiple timers are running.
- **Tray** — Left-click to reopen the picker. Right-click to pause, resume, switch languages or exit. Exiting PinSplit leaves the timer open. Closing the timer exits PinSplit.

| Shortcut | Action |
| --- | --- |
| Ctrl + O | Choose splits |
| Ctrl + P | Add a timer |
| Ctrl + L | Choose a layout |
| F1 / F2 / F5 | Help / Switch languages / Refresh timers |

## Compatibility and privacy

- If the timer disappears, check the selected window, restore the timer and verify pinning is on. Run the game and timer with the same standard permissions. Try windowed or borderless mode if exclusive fullscreen hides desktop windows.
- Designed for LiveSplit desktop. Other timers with their own window can use basic pinning. Browser tabs and launchers that switch processes may not work.
- PinSplit reads splits metadata and passes paths to LiveSplit. LiveSplit handles timing, saving, hotkeys and auto-splitting. PinSplit does not inject code into the game or edit saves, splits or layouts.
- Local selections and language preferences live in `%LOCALAPPDATA%\PinSplit\settings.xml` and `language.txt`. Redact personal paths before sharing screenshots.

## Verify and build

Compare this command’s output with the matching entry in the release’s `SHA256SUMS.txt`.

```powershell
Get-FileHash -Algorithm SHA256 .\PinSplit.exe
```

For releases with a `provenance.json` bundle, use the [GitHub CLI](https://cli.github.com/) to verify the build origin. GitHub provenance and Windows Authenticode serve different purposes. The executable does not have an Authenticode signature.

```powershell
gh attestation verify .\PinSplit.exe --repo Michae1o/Live-Split-Pin
```

To build from source, run these commands in PowerShell on Windows. The build uses the .NET Framework compiler. The package script rebuilds the app, checks both languages and creates release assets. Use an empty destination directory for packaging.

```powershell
.\Build.ps1
.\tests\Smoke.ps1
.\Package.ps1
```

The build produces `build\PinSplit.exe`. Release files go in `dist\`. Translations are in [Strings.xml](src/Strings.xml).

## License and credits

Released under the [MIT License](LICENSE). The icon adds a white pin to the LiveSplit mark. See [LiveSplit-LICENSE.txt](LiveSplit-LICENSE.txt). This independent community project is unaffiliated with Team Cherry and the LiveSplit project. It does not distribute Hollow Knight, LiveSplit or personal runs.
