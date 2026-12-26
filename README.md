<p align="center">
  <img src="logo.png" alt="TokenHound logo" width="128" />
</p>

# TokenHound 🐶

> **A non-intrusive desktop HUD for Windows 11 and Linux (Wayland) monitoring LLM usage, rate limits, and agent activity across AI coding tools.**

[![CI](https://github.com/dougcunha/TokenHound/actions/workflows/ci.yml/badge.svg)](https://github.com/dougcunha/TokenHound/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Windows 11](https://img.shields.io/badge/Platform-Windows%2011%20%7C%20Linux%20Wayland-0078D4?logo=windows11)](https://www.microsoft.com/windows)
[![UI](https://img.shields.io/badge/UI-WPF%20%7C%20GTK4-blue)](https://github.com/dotnet/wpf)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

TokenHound is a lightweight, peripheral desktop notch / HUD crafted for Windows 11 and Linux Wayland compositors (`gtk4-layer-shell`). It provides continuous, glanceable insight into token consumption, rate limit reset windows, and live agent activity across local AI coding assistants—without stealing window focus or cluttering your workspace.

---

## Key Features

- Dock the HUD at the top left, top center, top right, left edge, or right edge of your chosen monitor. Side placements use a vertical capsule. Drag a docked HUD to slide it along its edge; on the top edge it becomes Top left or Top right at the corners. Choose Free in the Position menu to place it anywhere. Placement is saved across launches.
- **Zero Focus Disruption**: On Windows 11, native Win32 interop (`WS_EX_NOACTIVATE` / `MA_NOACTIVATE`) prevents stealing focus. On Linux Wayland, GTK4 with `gtk4-layer-shell` (`zwlr_layer_surface_v1`) renders as an always-on-top layer surface with keyboard mode `None`.
- In **Settings > General**, choose a HUD size from 50% to 150% in 5% steps or select Small, Default, or Large. Click **Apply** to resize the HUD and save the setting.
- On Linux, **Settings > General** also lets you toggle the translucent HUD background and adjust transparency from 0% to 50%. Right-click the HUD and open **Position** to choose a dock location, move freely, or toggle **Overlap Top Bar**.
- Translucent (Acrylic) HUD background on Windows 11, on by default and switchable in Settings > General, with a transparency slider from 0 to 50 % (default 7 %; higher values reduce contrast over bright backgrounds). Settings explains why when Windows keeps it off. The HUD uses the solid background while Windows transparency effects are off, or while energy saver or high contrast is on.
- Enable or disable startup at logon in Settings (Windows shortcut/installer support or XDG autostart `.desktop` entry on Linux).
- **"Borrow, Don't Own" Principle**: Never initiates competing logins or asks for raw passwords. TokenHound safely reads existing local sessions (Windows Credential Manager / DPAPI on Windows, Secret Service `secret-tool` on Linux, and SQLite WAL databases in read-only mode with `FileShare.ReadWrite | FileShare.Delete`).
- **Zero Fake Data**: Strictly reports honest telemetry. If an API provider only exposes remaining quota without a total limit, TokenHound will never invent percentages or artificial denominators.
- **HTTP 429 Resilience & Persistence**: Backoff deadlines and rate-limit states are persisted to `%LOCALAPPDATA%\TokenHound\`, guaranteeing that restart cycles will never hammer provider endpoints under active penalty windows.
- **Self-Updating from GitHub Releases**: Checks the latest stable release periodically (every 24 h by default) and from the tray or HUD menu ("Check for Updates…"), asks before installing, verifies the download (size and SHA-256 when published), and restarts on the new version. See [Updates](#updates).
- **Antigravity activity monitoring** reuses daily counts for unchanged transcripts and reads long entries in reusable buffers. On Windows, file notifications let the HUD track activity without scanning the entire conversation history every two seconds.

The capsule uses inverse rounded joins where it meets a screen edge, and clicks outside its visible contour pass through to the application behind it. Additional ring animations remain separate follow-up work. See the [roadmap](docs/ROADMAP.md) for delivered features and planned scope.

---

## Supported Providers

| Provider | Integration Mechanism | Monitored Telemetry |
| :--- | :--- | :--- |
| **Claude Code** | `%USERPROFILE%\.claude\.credentials.json` | OAuth token, 5-hour rolling session quotas, 7-day limits |
| **Cursor** | Local SQLite (`state.vscdb`, WAL mode) | Session requests, plan thresholds, active agent status |
| **OpenAI Codex** | stdio JSON-RPC bridge & rollout logs | Execution tokens, rate-limit resets, active command states |
| **Google Antigravity / Gemini** | Language server IPC & Windows Credential Manager (`gemini:antigravity`) | 5-hour and weekly model-group quotas, session transcripts |
| **GitHub Copilot** | Borrowed `gh` / Copilot CLI OAuth token & internal quota API | Monthly premium interactions, reset windows, billing AI credits, active CLI sessions |
| **OpenCode Go** | Borrowed `auth.json` API key & official usage API | 5-hour rolling, weekly, and monthly quotas, process and session activity |
| **Cline** | Borrowed `providers.json` session & account API (`api.cline.bot`) | Credit balance, plan scope, local session token usage, free-model limit, hub/CLI activity |
| **Z.ai GLM** (soon) | Local config discovery & direct metering API | Coding plan usage, daily quota allocation |
| **Perplexity** (soon) | Isolated WebView2 session borrowing | Real-time search queries and rate limit quotas |

---

## Images

![HUD](screenshot.png)

### Provider Status

![Provider status window](ProviderStatus.png)

### Settings

![Settings: Providers](Settings-Providers.png)

![Settings: Cadence & Rate Limits](Settings-CadenceRateLimits.png)

## Architecture & Solution Structure

TokenHound is architected following Clean Architecture principles on **.NET 10**:

```text
TokenHound/
├── TokenHound.slnx                         # Solution file (native .NET 10 SLNX format)
├── ARCHITECTURE.md                         # Detailed architecture and technology rationale
├── AGENTS.md                               # Repository coding standards and invariants
│
├── src/
│   ├── TokenHound.Core/                    # Pure domain models, contracts, and policies (net10.0)
│   │   ├── Models/                         # Immutable snapshots, limit windows, agent sessions
│   │   ├── Contracts/                      # IUsageProvider, IActivityMonitor, ICredentialStore
│   │   └── Policies/                       # BackoffCalculator, RateLimitPolicy, RefreshSchedulePolicy
│   │
│   ├── TokenHound.Infrastructure/          # OS interop, storage, and providers (net10.0)
│   │   ├── Engine/                         # UsageStore, historical state persistence
│   │   ├── Security/                       # Credential Manager / DPAPI (Windows) & Secret Service (Linux)
│   │   ├── Storage/                        # SQLite WAL reader, safe shared file access
│   │   ├── System/                         # Process discovery, TCP table / /proc helpers, power events
│   │   └── Providers/                      # Provider adapters (Claude, Cursor, Codex, Gemini, Copilot, etc.)
│   │
│   ├── TokenHound.Presentation/            # Shared cross-platform ViewModels, placement & vector glyphs (net10.0)
│   │   ├── Presentation/                   # HudPlacementService, HudScale, ApplicationInfo
│   │   ├── UI/                             # Placement math, tray model, SVG glyph parser
│   │   └── ViewModels/                     # MVVM state, provider rings, status projection, settings
│   │
│   ├── TokenHound.App/                     # Windows Presentation Foundation desktop host (net10.0-windows)
│   │   ├── UI/                             # WPF windows, HUD controls, Bézier geometry, animations
│   │   └── Interop/                        # Win32 window styles, DWM blur, mouse hook
│   │
│   └── TokenHound.App.Linux/               # Linux Wayland GTK4 + gtk4-layer-shell desktop host (net10.0)
│       ├── Interop/                        # libgtk4-layer-shell.so.0 P/Invoke bindings
│       └── UI/                             # GTK4 HUD, Cairo vector rings, D-Bus StatusNotifierItem tray, dialogs
│
├── tests/
│   ├── TokenHound.Core.Tests/              # Unit tests for domain logic and backoff calculators
│   └── TokenHound.Infrastructure.Tests/    # Integration tests for storage, parsing, and DPAPI
│
└── docs/
    ├── specs/                              # 12 deep technical specifications
    └── design/                             # Visual design assets, layout coordinates, and mockups
```

---

## Updates

TokenHound updates itself from [GitHub Releases](https://github.com/dougcunha/TokenHound/releases):

- **When**: a check runs shortly after startup and then whenever the interval has elapsed; a balloon notification (no focus stealing) announces a new stable release. Choose **Check for Updates…** in the tray menu or the HUD right-click menu to check right away. Prereleases are ignored.
- **Your choice**: the update dialog offers **Update now**, **Later** (asks again at the next due check), and **Skip this version**.
- **Portable copies** (Windows `-fxdependent.zip` and Linux `-fxdependent.tar.gz`): the update is downloaded, verified, swapped in place with rollback on failure, and the app restarts (`TokenHound.App.exe` on Windows, `tokenhound` on Linux). A read-only folder is detected up front and the release page is offered instead.
- **Installed copies** (Windows setup): the installer runs silently for the current user (no elevation prompt) and the app restarts. Installed copies are recognized by the `TokenHound.installed` marker next to the executable.
- **Settings**: **Settings > Updates** turns automatic checks on or off and sets the interval in hours (`0` turns periodic checks off), stored in the `Update` section of `settings.json`.
- **Rate limits**: GitHub's unauthenticated limit (60 requests per hour) is respected; a `429` deadline is persisted in `%LOCALAPPDATA%\TokenHound\update-state.json` (or `~/.local/share/TokenHound/update-state.json` on Linux) and honored across restarts.

---

## Linux Installation

### Requirements

- A **Wayland compositor** supporting `zwlr_layer_surface_v1` (e.g., Pop!_OS COSMIC, Sway, Hyprland, KDE Plasma; falls back to a regular window on unsupported sessions)
- **[.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)** (`10.0` or newer)
- **System libraries**: `libgtk-4-1`, `libgtk4-layer-shell0`, and optionally `libsecret-tools` (`secret-tool`) for GNOME Keyring / Secret Service credential borrowing

### 1. Install system dependencies

**Ubuntu / Debian / Pop!_OS:**

```bash
sudo apt install libgtk-4-1 libgtk4-layer-shell0 libsecret-tools
```

**Fedora:**

```bash
sudo dnf install gtk4 gtk4-layer-shell libsecret
```

**Arch Linux:**

```bash
sudo pacman -S gtk4 gtk4-layer-shell libsecret
```

### 2. Download and install the release archive

Download `TokenHound-<version>-linux-x64-fxdependent.tar.gz` (or `linux-arm64`) from [GitHub Releases](https://github.com/dougcunha/TokenHound/releases), then extract and link the `tokenhound` launcher script:

```bash
mkdir -p ~/.local/opt/tokenhound ~/.local/bin
tar -xzf TokenHound-*-linux-x64-fxdependent.tar.gz -C ~/.local/opt/tokenhound
ln -sf ~/.local/opt/tokenhound/tokenhound ~/.local/bin/tokenhound
tokenhound
```

> [!NOTE]
> Always launch TokenHound using `tokenhound` (rather than `TokenHound.App.Linux` directly) so `libgtk4-layer-shell.so.0` is preloaded via `LD_PRELOAD` before GTK initializes, allowing the HUD to render as a non-focus-stealing Wayland layer surface. Ensure `~/.local/bin` is in your `PATH` (or invoke `~/.local/opt/tokenhound/tokenhound`).

### 3. Autostart on login

Open **Settings > General** and enable **Start TokenHound on login (XDG Autostart)** to create `~/.config/autostart/tokenhound.desktop` pointing to the `tokenhound` launcher.

---

## Getting Started

### Prerequisites

- **Windows 11** (Build 22000 or higher recommended) or **Linux (Wayland)** with the dependencies listed in [Linux Installation](#linux-installation)
- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (`10.0.400` or newer)

### Building & Running from Source

Clone the repository and build using the .NET CLI:

```powershell
# Clone the repository
git clone https://github.com/dougcunha/TokenHound.git
cd TokenHound

# Windows
dotnet restore TokenHound.slnx
dotnet build TokenHound.slnx --no-restore

# Linux (enables targeting the WPF project during solution builds)
dotnet restore TokenHound.slnx -p:EnableWindowsTargeting=true
dotnet build TokenHound.slnx --no-restore -p:EnableWindowsTargeting=true
```

To run the Linux GTK4 host from source:

```bash
./src/TokenHound.App.Linux/run-linux.sh
```

### Running Tests

After building the solution, run each test project through its Microsoft.Testing.Platform executable:

```powershell
dotnet run --project tests/TokenHound.Core.Tests/TokenHound.Core.Tests.csproj --no-build --no-restore -- --minimum-expected-tests 1
dotnet run --project tests/TokenHound.Infrastructure.Tests/TokenHound.Infrastructure.Tests.csproj --no-build --no-restore -- --minimum-expected-tests 1
```

---

## MCP Server

A thin tick on each timed quota bar marks the share of the window that has elapsed. If the fill extends past the tick, usage is ahead of an even pace. The tick appears only when TokenHound supplies both the duration and the reset time.

While TokenHound is running, it exposes the provider metrics behind the HUD to MCP clients through a local server. Two read-only tools are available: `list_provider_metrics` (every enabled provider) and `get_provider_metrics` (one provider by ID). Calls read TokenHound's current state; they never trigger a provider refresh or touch rate-limit deadlines.

| Transport | URL |
| --- | --- |
| SSE | `http://127.0.0.1:37653/mcp/sse` |
| Streamable HTTP | `http://127.0.0.1:37653/mcp` |

The server listens on loopback only and stops when TokenHound exits. If port 37653 is taken, the HUD keeps working and the log explains why MCP did not start.

### Installing in your harness

**Claude Code**

```powershell
claude mcp add --transport sse tokenhound http://127.0.0.1:37653/mcp/sse
```

**Codex CLI** — `~/.codex/config.toml`:

```toml
[mcp_servers.tokenhound]
url = "http://127.0.0.1:37653/mcp"
```

**Cursor** — `~/.cursor/mcp.json` (or `.cursor/mcp.json` in a project):

```json
{
  "mcpServers": {
    "tokenhound": { "url": "http://127.0.0.1:37653/mcp/sse" }
  }
}
```

**VS Code (GitHub Copilot)** — `.vscode/mcp.json`, or **MCP: Add Server** in the Command Palette:

```json
{
  "servers": {
    "tokenhound": { "type": "sse", "url": "http://127.0.0.1:37653/mcp/sse" }
  }
}
```

**Gemini CLI** — `~/.gemini/settings.json`:

```json
{
  "mcpServers": {
    "tokenhound": { "url": "http://127.0.0.1:37653/mcp/sse" }
  }
}
```

**OpenCode** — `opencode.json`:

```json
{
  "mcp": {
    "tokenhound": { "type": "remote", "url": "http://127.0.0.1:37653/mcp", "enabled": true }
  }
}
```

**Cline** — open **MCP Servers → Remote Servers**, name it `tokenhound`, and enter `http://127.0.0.1:37653/mcp/sse`.

For response fields, lookup states, null semantics, and the privacy boundary, see [docs/MCP.md](docs/MCP.md).

## HUD Feed

While TokenHound is running, it also writes the HUD content to `%LOCALAPPDATA%\TokenHound\hud.json` on Windows and `~/.local/share/TokenHound/hud.json` on Linux: the rings in HUD order, their hover card rows, and the busy state of each agent. Other local apps, such as a Herdr mod, read this file to show the same data. TokenHound replaces the file after each HUD change, every 30 seconds, and one last time at exit. See [docs/HUD-FEED.md](docs/HUD-FEED.md) for the contract.

---

## Technical Documentation

For in-depth specifications and implementation guides, explore the `docs/` folder:

- [ARCHITECTURE.md](ARCHITECTURE.md) - Rationale for WPF (.NET 10) vs. WinUI 3, design principles, and memory targets.
- [docs/specs/01-READING-STRATEGY-RESILIENCE.md](docs/specs/01-READING-STRATEGY-RESILIENCE.md) - Polling intervals, 429 backoff math, and offline caching.
- [docs/specs/02-WINDOWS-CREDENTIALS-SECURITY.md](docs/specs/02-WINDOWS-CREDENTIALS-SECURITY.md) - Credential Manager P/Invoke, DPAPI encryption, and SQLite WAL mechanics.
- [docs/specs/11-PROVIDER-COPILOT.md](docs/specs/11-PROVIDER-COPILOT.md) - GitHub Copilot lightweight internal quota, billing telemetry, and CLI activity heuristics.
- [docs/specs/12-PROVIDER-OPENCODE.md](docs/specs/12-PROVIDER-OPENCODE.md) - OpenCode Go credential borrowing, official quota telemetry, and read-only session activity.
- [docs/specs/](docs/specs/) - Dedicated specifications for each supported AI provider.
- [docs/MCP.md](docs/MCP.md) - Local MCP server (SSE and Streamable HTTP) exposing the current provider metrics to MCP clients.
- [docs/HUD-FEED.md](docs/HUD-FEED.md) - The `hud.json` file that shows the HUD content to other local apps, such as a Herdr mod.

---

## Acknowledgements

TokenHound was inspired by [codenotch](https://github.com/vinzdg/codenotch), a macOS notch-based monitor for AI coding tools. TokenHound is an independent implementation built from scratch for Windows 11.

The monochrome provider marks in `src/TokenHound.App/Assets/Logos/ProviderGlyphs.xaml` (Claude, Codex, Cursor, Antigravity, GLM and Perplexity) are ported from codenotch's `GlyphOutline`, used under its MIT license; Copilot, Grok, OpenCode, and Cline marks are flattened from official vendor SVGs or brand kits.

---

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
