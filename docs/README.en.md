# Codex Quota Meter

[简体中文](../README.md) · [Download v0.3.0 for Windows x64](https://github.com/Cotorage/codex-quota-meter/releases/tag/v0.3.0)

> The local v0.3.1-preview.1 build refreshes every minute. The published v0.3.0 release refreshes every five minutes.

See how much Codex quota you have left under your desktop pet or in the Windows notification area. The meter exits when the desktop app’s main process ends.

**Smart mode** follows your pet by default. Hide the pet and the remaining percentages appear in the taskbar. Click either number to see both balances and reset times.

![Tray icons and details in light and dark themes. Blue marks five hours and teal marks the weekly limit.](tray-en.png)

![Light and dark themes showing weekly quota, both limits, and low balances](preview-en.png)

Both previews use simulated data.

## Get started

You’ll need 64-bit Windows, .NET Framework 4.8, the packaged Codex desktop app and a signed-in Codex CLI. The meter looks for the bundled `codex.exe` first, then checks `PATH`.

1. Download `CodexQuotaMeter-v0.3.0-win-x64.zip` and `SHA256SUMS.txt` from the [v0.3.0 release](https://github.com/Cotorage/codex-quota-meter/releases/tag/v0.3.0). The executable is unsigned. Compare the result of `Get-FileHash .\CodexQuotaMeter-v0.3.0-win-x64.zip` with the published checksum.
2. Extract the ZIP. Open the Codex desktop app.
3. Run `CodexQuotaMeter.exe`. Hover over the bar or tray icon for remaining percentages and reset times.

**Upgrading?** Run `ExitMeter.cmd` in the old folder, extract the new ZIP into that folder and start the meter again. Keeping the same path preserves your startup task, display mode, theme and language settings.

## Language

The meter follows the Windows display language by default. If Windows is set to Chinese, the meter uses Simplified Chinese. Otherwise it uses English. Right-click the bar or either tray number and open **语言 / Language**. Choose **Follow system**, **简体中文** or **English**. Changes take effect immediately and persist across restarts, independently of your theme.

## Display modes

Right-click the bar or tray icon and open **Display mode**. Your choice is saved.

- **Smart** (default) follows your pet. If the pet is hidden or disabled, the tray numbers appear within about a second. The bar takes over when the pet returns.
- **System tray** always shows remaining quota in the notification area and stops tracking the pet.
- **Desktop pet** hides the bar and pauses new queries when the pet is hidden.

The tray shows **remaining** percentages. Blue underlines the five-hour balance and teal underlines the weekly balance. Click either number for details and reset times. Click again or press Esc to dismiss. The numbers adapt to the taskbar theme. The details panel uses the meter theme.

If Codex reports only one limit, you’ll see one number or bar. Balances turn amber at 20% and red at 10%. Windows can reorder or hide the two icons separately. Drag hidden icons out of the taskbar overflow **∧** to keep them visible. Running the program again opens the menu.

Right-click and choose **Refresh quota** or **Quit**. Under **Theme**, you can match Codex or Windows, or select a fixed light or dark theme. If the pet is hidden, run `ExitMeter.cmd` to quit.

For optional automatic startup, run `EnableAutoStart.cmd`. This creates a per-user Windows scheduled task triggered by desktop app launches. Run `DisableAutoStart.cmd` before moving or deleting the folder.

## Troubleshooting

- **No meter** — Launch the desktop app first. The meter exits if it can’t find the packaged host. A client update can also change the pet toolbar and break detection.
- **Gray bar with an orange dot** — The last reading is stale. Check your connection and CLI sign-in, then refresh.

## Privacy

The meter uses Windows UI Automation to locate the toolbar and samples cursor position and left-button state to follow drags. It doesn’t capture screenshots or read chat text.

The bar and tray share a reading from `account/rateLimits/read` through `codex app-server --stdio`. The meter refreshes once a minute and waits a full minute after a failed read before retrying. The CLI handles authentication. The meter stores your preferences in `theme.txt`, `display.txt` and `language.txt` under `%LOCALAPPDATA%\CodexQuotaMeter`.

Optional 30-minute diagnostics under `%LOCALAPPDATA%\CodexQuotaMeter\Logs` include timestamps, screen coordinates, visibility, refresh status, and resource usage. Review logs before sharing.

## Build and test

Close the meter, then run these commands from the repository root in Windows PowerShell 5.1.

```powershell
.\build.ps1
.\tests\BuildTests.ps1
```

The offline tests cover quota parsing, movement, rendering, themes, display modes and process lifetime. Add `-TraySession` to the test command to briefly display a test bar, tray icons and details panel on an interactive Windows desktop.

Independent project. Licensed under [GPL-3.0-only](../LICENSE). [Source for v0.3.0](https://github.com/Cotorage/codex-quota-meter/tree/v0.3.0).
