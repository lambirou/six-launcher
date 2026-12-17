<p align="center">
  <img src="src/Assets/Icone.svg" width="96" alt="">
</p>

<h1 align="center">SixLauncher</h1>

<p align="center">
  <strong>One launcher. All engines. Keep your settings when you switch builds.</strong>
</p>

<p align="center">
  <a href="https://github.com/lambirou/six-launcher/releases"><strong>Download SixLauncher</strong></a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="https://github.com/lambirou/six-launcher/issues">Report a bug</a> ·
  <a href="#contributing">Contribute</a>
</p>

SixLauncher brings **LARP AMD, LarpCity, Vodka Vodka RDNA and Others** together. Compare graphics profiles, install engine builds side by side and switch back to a working setup without rebuilding your configuration.

![SixLauncher home screen with engine selection, active profile and launch controls](docs/screenshots/wpf-home.png)

_SixLauncher 2 for Windows (WPF) · Home screen with the game title blurred._

| Profiles                                                                                                         | Graphics settings                                                                                                         |
| ---------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| [![Duplicate an existing Windows profile](docs/screenshots/wpf-profiles.png)](docs/screenshots/wpf-profiles.png) | [![Adjust console and display settings on Windows](docs/screenshots/wpf-settings.png)](docs/screenshots/wpf-settings.png) |

<details>
<summary>Preview SixLauncher 3 · Windows, macOS and Linux (Avalonia)</summary>

![SixLauncher home screen with engine selection, active profile and launch controls](docs/screenshots/home.png)

</details>

> [!IMPORTANT]
> **Game launch is available on Windows only.** On macOS and Linux you can manage profiles, switch builds and check Windows packages for missing files. SixLauncher bundles .NET and Avalonia. Supply your own engine packages and game files.

## Download SixLauncher 3

Choose the archive ending in the suffix below from [GitHub Releases](https://github.com/lambirou/six-launcher/releases). Extract the entire archive before opening the app.

| Platform            | Archive suffix       | Open              |
| ------------------- | -------------------- | ----------------- |
| Windows x64         | `win-x64.zip`        | `SixLauncher.exe` |
| macOS Apple Silicon | `osx-arm64.zip`      | `SixLauncher.app` |
| macOS Intel         | `osx-x64.zip`        | `SixLauncher.app` |
| Linux x64           | `linux-x64.tar.gz`   | `SixLauncher`     |
| Linux ARM64         | `linux-arm64.tar.gz` | `SixLauncher`     |

Linux requires an X11 or XWayland desktop session. The macOS preview is a development build. Gatekeeper may block it because it has not been notarized.

## Quick start

The interface is in French. The labels below match the buttons in the app.

1. Open **Moteurs** (Engines), select an engine and choose **Importer un ZIP**. Pick a trusted local archive and confirm activation. You can also open the engine folder and install your package manually.
2. On **Accueil** (Home), check your engine and profile. Select **Dossier du jeu** and choose the folder containing `game_scarlett_master.exe`.
3. Open **Diagnostic** to check for missing files, dependencies and shaders.
4. On Windows, select **Jouer** (Play). SixLauncher writes the active profile to the engine before starting it.

If the game closes immediately, open the latest entry in **Historique** (History) and check the engine logs. “Démarré” means Windows started the process. It does not confirm that the game finished loading.

## Try new settings without losing your baseline

The screenshots below show the version 3 interface (Avalonia).

| Profiles                                                                                                        | Graphics settings                                                                                                               |
| --------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| [![Duplicate or import a profile in SixLauncher](docs/screenshots/profiles.png)](docs/screenshots/profiles.png) | [![Console profile, resolution, frame rate and scaling controls](docs/screenshots/settings.png)](docs/screenshots/settings.png) |
| Keep a working profile and edit a copy.                                                                         | Compare Series S and Series X settings.                                                                                         |

SixLauncher remembers edits immediately. **Appliquer au moteur** (Apply), **Ctrl+S** (**⌘S** on Mac) or **Jouer** writes them to the engine. Profiles are grouped by engine and primary display resolution. Windows also detects the GPU and video memory.

| Goal                              | What to do                                                                                       |
| --------------------------------- | ------------------------------------------------------------------------------------------------ |
| Test a different resolution       | Open **Profils**, duplicate **Actuel** (Current), then edit and apply the copy.                  |
| Keep changes made in game         | Choose **Profils → Reprendre les réglages du moteur** to create a profile from the engine files. |
| Return to the original build      | Choose **Moteurs → Version initiale**. Imported builds stay in separate folders.                 |
| Restore settings and key bindings | Open **Sauvegardes**, restore a copy and apply it. Game progress is separate.                    |

### Keyboard and controller

Use **Q / E** to switch tabs, the **arrow keys** to navigate and adjust settings, **Enter** to confirm and **Esc** to return home. On Windows, use **LB / RB** and the D-pad on an XInput controller.

### Storage and upgrades

SixLauncher keeps base engines in `apps/` and profiles, imported builds, backups and history in `data/`, under `SixLauncher/` in your local application data directory. Game saves and caches stay with their respective builds.

**Portable Windows installs** work when either `apps/` or `data/` sits beside the executable. To upgrade from version 2, keep those folders and extract version 3 alongside them.

## Contributing

**You can test the interface without a game or engine package.** The built-in smoke test uses four mock engines. It checks all eight screens at three widths, reloads saved state and imports a ZIP.

### Run locally

Install the .NET 10 SDK and run these commands from the repository root in a graphical desktop session.

```sh
dotnet run --project SixLauncher.csproj -- --smoke-test
dotnet run --project SixLauncher.csproj
```

### Pick a first contribution

- **Reproduce a bug.** [Open an issue](https://github.com/lambirou/six-launcher/issues/new) with the launcher version, OS, architecture, engine build, steps to reproduce and expected versus actual behavior. Remove personal paths from logs and screenshots.
- **Test keyboard navigation.** Try a compact window. For layout issues, include a screenshot, window dimensions and display scaling.
- **Work on a macOS or Linux adapter.** Check paths, working directory and launch arguments. Document Series S/X selection, whether gameplay starts, log output and whether the same profile loads after restarting.

| Directory                     | What lives here                                                                 |
| ----------------------------- | ------------------------------------------------------------------------------- |
| [src/Core](src/Core/)         | Engine catalog, hardware detection, profiles and archives                       |
| [src/UI](src/UI/)             | Shared pages and actions                                                        |
| [src/Avalonia](src/Avalonia/) | Version 3 desktop interface and [smoke test](src/Avalonia/LauncherSmokeTest.cs) |
| [src/WPF](src/WPF/)           | Legacy Windows interface                                                        |

Create a branch in your fork and open a focused pull request. Describe the problem and how you tested the change. Include before-and-after screenshots for visual changes. Keep engine packages, game files and personal data out of the repository.

<details>
<summary><strong>Package a self-contained version 3 build</strong></summary>

The following Windows x64 example uses the .NET 10 SDK and Python 3.12.

```powershell
dotnet publish SixLauncher.csproj -c Release -r win-x64 --self-contained -o dist/win-x64
python package.py dist/win-x64 win-x64 3.0.0
```

Replace all three occurrences of `win-x64` with your target runtime identifier. [package.py](package.py) writes the archive and SHA-256 checksum to `dist/`. Run the published executable with `--smoke-test` in a desktop session. On macOS, look inside `SixLauncher.app/Contents/MacOS/`.

The [release workflow](.github/workflows/release.yml) builds all five targets and prepares a draft release for version tags.

</details>

<details>
<summary><strong>Version 2 · Legacy Windows WPF guide</strong></summary>

### Sprint Crépuscule

Version 2 targets Windows x64 and .NET Framework 4.8. It uses `apps/larp-amd`, `apps/larpcity-amd`, `apps/vodka` and `apps/vodka-rdna`. The file `dist/six-launcher.ini` selects the base LARP AMD folder under `apps/`. Engines and game data remain external.

- **Window controls** sit next to the GPU name. Drag the header to move the window or double-click to maximize and restore it. Drag the edges to resize.
- **Accueil** lets you select an engine, profile and game folder. **Actuel** starts with the existing engine settings. Each engine, GPU, video memory and primary resolution combination has its own profiles. **Matériel** suggests a starting point. The displayed frame rate is a target.
- **Profiles** retain edits until you apply them with **Ctrl+S** or **Jouer**. Import in-game changes with **Profils → Reprendre les réglages du moteur**.
- **Navigation** uses the keyboard shortcuts above. On XInput controllers, use **LB / RB**, the D-pad, **A / B**, **X** for subtabs and **Y** to play. Windows dialogs may require a keyboard or mouse.
- **Diagnostic** checks game files, engine files, dependencies and shaders. **Historique** keeps the last 300 attempts. Select a row for details. A successful process start does not guarantee in-game stability.
- **Moteurs** imports trusted ZIP files into separate folders. Confirm activation, switch builds with the arrows or choose **Version initiale**. Saves and caches stay in place. Vodka reuses missing local libraries only when their hashes match the manifest. If a shader folder is missing, the launcher reuses local shaders from the same engine.
- **Sauvegardes** saves settings and bindings as JSON. Restore a copy and apply it with **Ctrl+S**. LARP AMD ZIP exports contain the engine files already applied. Game progress is separate.

Keep the project’s `data/` folder during upgrades. It contains `sixlauncher.json`, `backups/`, `versions/` and `logs/`.

### Build and test

Run from the project root with Windows PowerShell and .NET Framework 4.8 installed.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Sprint.ps1 -LocalPackages
```

The build creates `dist/six-launcher.exe`, the default test target. Omit `-LocalPackages` to use only temporary fixtures. With the flag, tests also inspect local packages read-only and extract available archives into a temporary folder. Only a mock executable receives the launch command.

### Rebuild the Windows ZIP

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package-windows.ps1 -Version v2.0.0
```

The script builds and tests the executable, then writes a ZIP and SHA-256 checksum to `dist/`. The archive contains the executable, `six-launcher.ini` and this guide. Building requires no engine or game files.

</details>

## License

SixLauncher is licensed under the [GNU General Public License v3.0](LICENSE).

The bundled Anton font is licensed separately under the [SIL Open Font License 1.1](src/Assets/Anton/OFL.txt).
