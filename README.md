# Token Monitor for CC in Win

[![Release](https://img.shields.io/github/v/release/Ashikaga1974/Token_Monitor_For_Win)](../../releases)
[![Build](https://img.shields.io/github/actions/workflow/status/Ashikaga1974/Token_Monitor_For_Win/build.yml?branch=main)](../../actions/workflows/build.yml)
![Stack](https://img.shields.io/badge/Stack-.NET%2010%20%2B%20WPF-blue)
![Platform](https://img.shields.io/badge/Platform-Windows-lightgrey)
![License](https://img.shields.io/badge/License-MIT-green)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buy-me-a-coffee&logoColor=black)](https://buymeacoffee.com/buellsunited)

A small WPF widget for Windows that keeps an eye on your Claude Code limits: the
5-hour session, the weekly limit, the current burn rate and the estimated time
until a limit runs out. It sits on the desktop, shows a warning before you hit
a limit and stays out of the way in the tray.

Native C#/WPF port of the KDE Plasma widget
[Token_Monitor_for_CC](https://github.com/Ashikaga1974/Token_Monitor_for_CC). The
calculation logic (burn rate, budget pace, projection) comes from its Python
backend.

## Contents

- [Features](#features)
- [Screenshots](#screenshots)
- [How it works](#how-it-works)
  - [Privacy](#privacy)
- [Usage](#usage)
- [Languages](#languages)
  - [Add your own language](#add-your-own-language)
- [Requirements](#requirements)
- [Download](#download)
- [Build & Run](#build--run)
- [Project Structure](#project-structure)
- [Tests](#tests)
- [Contributing](#contributing)
- [License](#license)
- [Support](#support)

## Features

- **Session and weekly limit** with usage bar, burn rate, ETA and reset time
- **Burn charts** showing actual usage against the budget pace and a projection;
  the weekly chart switches between 7h / 24h / 7d / 1M
- **"Exhausted before reset" alarm** when the current pace hits the limit early
- **Session history**: a week grid of past 5-hour sessions with peak usage, share
  of the weekly limit, key figures and a detail curve per session
- **Notifications** (tray balloon) at configurable usage thresholds
- **Current model** and number of running Claude Code instances in the header
- **Auto-hide** to the right screen edge, revealed by touching the edge; the
  **pin** in the header turns it off with one click
- **Theming** (light/dark/system) and adjustable opacity
- **Languages**: English and German built in, switchable at runtime, extendable
  with your own JSON files
- **Tray icon** with instance count and current usage in the tooltip
- Lines up with the [VSCode Workspace Switcher](https://github.com/Ashikaga1974/VSC-Workspace-Changer),
  which can stack itself on top of this widget

## Screenshots

| Screenshot | What you see |
|---|---|
| <img src="docs/img/CC_light.png" width="325" alt="Widget, light theme"> | **Widget (light theme)**: the header has the activity dot, the version (click it for the About dialog), the number of active Claude Code instances and the current model, plus the pin / settings / close icons and the clock icon for the session history. Below it the 5-hour **session** and the **weekly** limit, each with a usage bar, burn rate and ETA, reset time and an "exhausted before reset" alarm. The burn charts show actual usage against the budget pace (dashed diagonal) and the projection (orange). The footer shows the status, the time of the last update and the manual refresh button. |
| <img src="docs/img/CC_dark.png" width="325" alt="Widget, dark theme"> | **Widget (dark theme)**: the same widget in the dark color scheme. The theme follows the Windows mode by default and can be fixed to light or dark in the settings. |
| <img src="docs/img/CC_history.png" width="325" alt="Session history, week grid"> | **Session history**: the 5-hour sessions of one week, one row per day. Each block shows the peak usage in bold and the share of the weekly limit ("Wk"); sessions at the limit get a warning sign and a red bar. The key figures above count the sessions, their average peak and how many reached the limit. The arrows switch between weeks. |
| <img src="docs/img/CC_history_detail.png" width="325" alt="Session history, usage curve of one session"> | **Session details**: a click on a session opens its usage curve below the grid, with the budget pace as a dashed diagonal. A second click closes it. |
| <img src="docs/img/CC_settings.png" width="325" alt="Settings"> | **Settings**: language picker with a live "% translated" hint and the language folder tools, theme, refresh interval, opacity, notification thresholds, autostart, always on top and auto-hide. Every setting has a one-line description beneath its control. The list scrolls, "Save and close" and "Reset" stay at the bottom. |

## How it works

- Reads the OAuth token from `%USERPROFILE%\.claude\.credentials.json`
  (`claudeAiOauth.accessToken`) and queries the Anthropic usage API at
  `https://api.anthropic.com/api/oauth/usage`.
- The API is only queried while a Claude Code session is running (detected via
  WMI process command lines) or when you trigger a manual refresh. A minimum
  interval of 3 minutes and an HTTP 429 backoff keep it clear of rate limits.
- The current model comes from the most recently modified session transcript
  (`%USERPROFILE%\.claude\projects\*\*.jsonl`, last assistant message; subagent
  transcripts are ignored), with `model` in `settings.json` as fallback.
- History is stored in SQLite at `%LOCALAPPDATA%\TokenMonitorForCcInWin\history.db`,
  settings in `%LOCALAPPDATA%\TokenMonitorForCcInWin\widget-settings.json`.
  Snapshots are kept for 60 days.
- The session history is derived from these snapshots. Usage from times when the
  widget was not running is not included.
- `CLAUDE_CONFIG_DIR` is honored if you keep the Claude Code config elsewhere.

### Privacy

The OAuth token is read locally and only sent to `api.anthropic.com` to fetch
your usage. The widget does not talk to any other server, has no telemetry, and
keeps its history and settings on your machine. The token is never written to
its own files.

## Usage

- The widget starts at the bottom right with a 20 px gap to the screen edges,
  same as the VSCode Workspace Switcher. You can drag it anywhere; the moved
  position is not restored on the next start, on purpose.
- The **gear** in the header opens the settings, a second click closes them
  again. The tray menu opens them as well.
- The **clock** in the header switches between the overview and the session
  history. Click a session for its usage curve, click it again to close it.
  "At limit" counts sessions that reached the highest active notification
  threshold (95% if none is active).
- The **pin** keeps the widget in place: pinned means auto-hide is off.
- The **version** below the title opens the About dialog with version,
  manufacturer, website and license.
- The **X** only hides the widget to the tray. Exit it from the tray menu.

## Languages

The app ships with English and German and can be switched at runtime under
**Settings → Language**, without a restart. Languages are plain JSON catalogs:
the built-in ones are embedded (`src/TokenMonitorForCcInWin.App/Resources/Lang/*.json`),
and you can add or override them with files in your user folder. No SDK, no
rebuild.

### Add your own language

1. Open **Settings → Language** and click **Open language folder**. This opens
   `%LOCALAPPDATA%\TokenMonitorForCcInWin\lang\` (created on first use).
2. Click **New language from template** and enter a BCP 47 culture code (e.g.
   `fr`). This writes `template.fr.json` into that folder with every key and the
   English text as context.
3. Rename the file if you like, then edit it in any text editor: set
   `meta.culture` and `meta.name`, and translate the values under `strings`.
   Keep the keys and the `{0}`, `{1}` placeholders unchanged.
4. Back in Settings, click **Reload**. Your language appears in the dropdown and
   a completeness hint (`N% translated`) shows how many keys are still missing.

Broken JSON or missing keys never crash the app: unknown or missing keys fall
back to the built-in English value. A file whose `meta.culture` matches a
built-in language (`de`, `en`) overrides it key by key, so you can also fix a
single translation without copying the whole catalog.

See [docs/example-lang.json](docs/example-lang.json) for a minimal catalog.

## Requirements

- Windows
- Claude Code, signed in with a Claude account (the widget reads its OAuth token)
- .NET 10 SDK to build from source (target: `net10.0-windows`, WPF)

## Download

Grab the latest build from the [Releases page](../../releases) and run
`TokenMonitorForCcInWin.App.exe`. Each push to `main` also produces a build as
an artifact of the [Build workflow](../../actions/workflows/build.yml). The
build is self-contained and published as a single file, so no separate .NET
runtime is needed.

## Build & Run

```powershell
dotnet build Token_Monitor_for_CC_in_Win.slnx -c Debug
dotnet run --project src/TokenMonitorForCcInWin.App
```

## Project Structure

| Project | Purpose |
|---|---|
| `TokenMonitorForCcInWin.Core` | Data models, calculations, SQLite history, API client, process detection, localization loading |
| `TokenMonitorForCcInWin.App` | WPF desktop widget, settings and About dialogs, tray icon |
| `TokenMonitorForCcInWin.Tests` | xUnit tests |

## Tests

```powershell
dotnet test Token_Monitor_for_CC_in_Win.slnx
```

## Contributing

Bug reports, ideas and pull requests are welcome. See
[CONTRIBUTING.md](CONTRIBUTING.md) for setup and conventions.

## License

MIT, see [LICENSE.txt](LICENSE.txt).

## Support

Token Monitor for CC in Win is free and open source, developed and maintained
in my spare time. If it's useful to you, a contribution is welcome, but never
required. No feature will ever be paywalled.

[![Buy Me a Coffee](https://cdn.buymeacoffee.com/buttons/v2/default-yellow.png)](https://buymeacoffee.com/buellsunited)
