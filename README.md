<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/six-launcher.svg#still">
  <img src="docs/images/six-launcher.svg" alt="SixLauncher for Windows, macOS and Linux">
</picture>

**Install engine builds side by side, compare graphics profiles and switch back to a working setup.** SixLauncher bundles .NET and Avalonia. You supply the engine packages and game files.

[Quick start](#quick-start) · [Screenshots](#screenshots) · [Troubleshooting](#troubleshooting) · [Build from source](#building-from-source) · [Contribute](#contributing)

## Download SixLauncher 3.0.5

**Play on Windows.** On macOS and Linux, you can manage profiles, switch builds and check Windows engine packages for missing files.

| Platform | Download | Size | Verify | Open |
| :--- | :--- | ---: | :--- | :--- |
| Windows x64 | **[Download ZIP](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-win-x64.zip)** | 44.3 MiB | [SHA-256](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-win-x64.zip.sha256) | `six-launcher.exe` |
| macOS Apple Silicon | **[Download ZIP](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-osx-arm64.zip)** | 43.2 MiB | [SHA-256](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-osx-arm64.zip.sha256) | `SixLauncher.app` |
| macOS Intel | **[Download ZIP](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-osx-x64.zip)** | 45.1 MiB | [SHA-256](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-osx-x64.zip.sha256) | `SixLauncher.app` |
| Linux x64 | **[Download tar.gz](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-linux-x64.tar.gz)** | 42.3 MiB | [SHA-256](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-linux-x64.tar.gz.sha256) | `SixLauncher` |
| Linux ARM64 | **[Download tar.gz](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-linux-arm64.tar.gz)** | 40.2 MiB | [SHA-256](https://github.com/lambirou/six-launcher/releases/download/v3.0.6/SixLauncher-v3.0.6-linux-arm64.tar.gz.sha256) | `SixLauncher` |

[Release notes](https://github.com/lambirou/six-launcher/releases/tag/v3.0.6) · [All releases](https://github.com/lambirou/six-launcher/releases)

> [!NOTE]
> **Using SCL?** Version 3.0.5 supports SCL as a fifth engine alongside LARP AMD, LarpCity AMD, Vodka and Vodka RDNA. Download the complete ZIP from the [SCL v1.0.0-beta release](https://github.com/lambirou/scl/releases/tag/v1.0.0-beta), then in SixLauncher choose **Engines > SCL > Import a ZIP**.

> [!NOTE]
> **From a source build on Windows?** The current build adds LarpMoreBetter v0.8.1 as a sixth engine. Download the [complete v0.8.1 ZIP](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.8.1), since the drop-in package alone is not supported, and extract it to `apps/larp-more-better`. The first **Play** opens `larp-launcher.exe` so you can configure the game folder. Later launches use `--play` when `lmb.toml` exists. Settings stay in the native tool.

The source build also supports [Vodka Continued](https://codefloe.com/ClemEsBot1/vodka-continued) as a separate engine. Import its complete Windows ZIP under **Engines > Vodka Continued**, or extract it to `apps/vodka-continued`. SixLauncher uses its own isolated settings and save folder; existing Vodka saves are not copied automatically. The Windows executable is required; the Linux tarball is not supported by the ZIP importer.

Linux requires an X11 or XWayland desktop session. The macOS preview is a development build that has not been notarized, so Gatekeeper may block it on first launch.

## Quick start

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/workflow.svg#still">
  <img src="docs/images/workflow.svg" alt="Import a local engine ZIP, select a profile, check files and shaders, then launch on Windows.">
</picture>

Extract the entire SixLauncher archive into a writable folder. Open the app inside `six-launcher/` using the filename in the table above.

1. Open **Engines**, select an engine and choose **Import a ZIP**. Pick a trusted local archive and confirm activation. You can also open the engine folder and install a package manually.
2. On **Home**, check the selected engine and profile, then choose **Game folder** and select the folder containing your game executable.
3. Open **Diagnostics** to check for missing files, dependencies and shaders.
4. On Windows, select **Play**. SixLauncher writes the active profile to the engine before starting it.

If the game closes immediately, open the latest entry in **History** and check the engine logs. A started process confirms that Windows launched the engine. It does not confirm that the game finished loading.

## Screenshots

| Home | Profiles |
| :--- | :--- |
| [![SixLauncher home screen with engine selection, active profile and launch controls](docs/screenshots/home.png)](docs/screenshots/home.png) | [![Duplicate or import a profile in SixLauncher](docs/screenshots/profiles.png)](docs/screenshots/profiles.png) |

| Graphics settings |
| :--- |
| [![Console profile, resolution, frame rate and scaling controls](docs/screenshots/settings.png)](docs/screenshots/settings.png) |

Keep a working profile and edit a copy when you want to test new settings. SixLauncher remembers edits immediately. **Apply to engine**, <kbd>Ctrl</kbd> + <kbd>S</kbd> (<kbd>⌘</kbd> + <kbd>S</kbd> on macOS) or **Play** writes them to the engine. Profiles are grouped by engine and primary display resolution.

| Goal | What to do |
| :--- | :--- |
| Test a different resolution | Duplicate the current profile, then edit and apply the copy. |
| Keep changes made in game | On **Profiles**, create a profile from the current engine settings. |
| Return to the original build | Select the initial version from the Engines page. Imported builds stay in separate folders. |
| Restore settings and key bindings | Restore a copy from Backups and apply it. Game progress stays separate. |

## Troubleshooting

| Symptom | What to try |
| :--- | :--- |
| The app does not open after extraction | Extract the entire archive into a writable folder and open the executable from the extracted `six-launcher` folder. |
| The game folder cannot be found | Select the folder that directly contains the game executable expected by the selected engine. |
| Diagnostics report missing files | Install the engine package again or import a complete trusted archive. |
| The game closes immediately | Open the latest History entry, read the engine logs and rerun Diagnostics. |
| macOS blocks the preview build | The preview has not been notarized. Open it through the macOS privacy settings in System Settings when you trust the download. |
| Linux starts without a window | Use an X11 or XWayland desktop session. |

> [!WARNING]
> Download builds from [GitHub Releases](https://github.com/lambirou/six-launcher/releases). Compare the archive SHA-256 hash with the linked checksum file before running it. Never run scripts or commands posted in issue comments.

## Technical details

<details>
<summary><strong>Engine settings and files</strong></summary>

The shared catalogue is built from the files supplied with the selected build and drives display, validation, reset and apply. Use search to find a key across every settings tab. Resetting a section restores defaults for the selected build. Settings that require a restart or belong to an unconfirmed engine family are labelled explicitly. Unknown keys already present in native files are preserved.

| Engine | Native settings read and written | Controls and prompts |
| :--- | :--- | :--- |
| LARP AMD | `launcher-options.json` rows, `settings.ini`, `options.ini` and `launcher.ini` | `controls.ini` actions and free-text bindings with legacy `bindings.ini` retained for older builds |
| LarpCity AMD | All `settings.ini` keys grouped by native section, plus `options.ini`, `menu_style.ini`, `controls.ini` and prompts in `user.env` | Documented actions, sensitivity, invert-Y, driving and aircraft controls as editable text or choices |
| Vodka 0.7.7, 0.8.1, 0.9.0-rc.4 | `data/7952987A/settings.ini`, `bindings.ini`, `ultrawide/uw-options.ini` and launch variables stored in `six-launcher.ini` | Full binding catalogue, keyboard and controller prompts, scaling, frame generation, latency and advanced title keys. The 0.9 build adds frame pacing, a color filter, a performance panel key, experimental neural rendering controls and extra resolution choices |
| Vodka RDNA 1.4.1 | The same native files under the package data root, with variant-only fields for latency, pipeline workers, overlay language, diagnostic mode and script hooks | Variant controls appear only on the matching build family |

Version detection preserves exact suffixes such as `-rc.4`. For a first import from the official Windows ZIP, which ships without `D3D12Core.dll`, extract the verified build into `apps/vodka` and run the official launcher once to prepare its dependencies. Later updates can be imported as ZIP archives from SixLauncher. On import, missing runtime DLLs are reused from an installed build of the same engine family when their SHA-256 hash matches the target runtime manifest. Import was verified in isolation with 0.8.1, 0.9.0-rc.3 and 0.9.0-rc.4. The build and smoke test pass.

SixLauncher sets `LARP_DATA_DIR` to the selected Vodka package data folder so settings, saves and caches stay isolated between installations. Native presentation fields that cannot be mapped safely to the engine remain owned by that engine and are left untouched.

</details>

<details>
<summary><strong>Game saves, archives and transfers</strong></summary>

The Saves page scans the selected engine save tree and lists only complete game containers. Player data, settings profiles and photos are excluded. Each entry shows the engine build, account, path, slot or version folder and integrity result. Dates use the internal container timestamp in UTC when available and an estimated date from progression files otherwise. Equal or uncertain candidates are shown together and are never selected automatically.

- **Archive** writes a portable ZIP under `data/save-archives/` with a manifest, game date, archive date, format version, file sizes, file timestamps and SHA-256 hashes. Archives can be named, exported, imported and verified from the interface. Import rejects absolute or escaping paths, duplicate or extra payload entries, inconsistent sizes and altered hashes.
- **Archive after play** captures the current containers before launch and archives only containers whose fingerprint changed after the game exits. An ambiguous newest save produces no archive and reports the ambiguity. A pending snapshot is kept in `data/save-auto-archive.json` and retried on the next startup.
- **Transfer or restore** asks for the target engine and account, warns about a newer target save, verifies the staged copy, backs up the target under `data/save-backups/`, writes a transaction journal and replaces only the selected container. The source and neighbouring saves stay untouched, and Undo restores the previous target after success.

Cross-engine transfers stay disabled until a save has actually been loaded and saved again in the target game. Different builds of the same engine also require explicit validation. All write actions are blocked while the target game runs, when source and destination match, when accounts conflict, when formats are incompatible, when hashes differ or when free space is insufficient.

| Source → Target | LARP AMD | LarpCity AMD | Vodka | Vodka RDNA |
| :--- | :--- | :--- | :--- | :--- |
| LARP AMD | Same build enabled | Blocked pending validation | Blocked pending validation | Blocked pending validation |
| LarpCity AMD | Blocked pending validation | Same build enabled | Blocked pending validation | Blocked pending validation |
| Vodka | Blocked pending validation | Blocked pending validation | Same build enabled | Blocked pending validation |
| Vodka RDNA | Blocked pending validation | Blocked pending validation | Blocked pending validation | Same build enabled |

</details>

<details>
<summary><strong>Recovery after an interruption</strong></summary>

Transactions use `data/save-transfer-journal.json`. On startup and when the Saves page opens, SixLauncher recovers pending states automatically. A prepared transfer restores the previous container. A verified transfer rechecks the installed target fingerprint before completing cleanup. An interrupted undo restores the verified backup of the previous target.

When recovery reports a fingerprint or backup error, the files stay in place. Close the game, keep the journal, the `save-backups/` folder and the target container, then inspect the reported path before retrying. Do not delete the journal or a backup while a transfer remains unresolved.

</details>

<details>
<summary><strong>Languages, keyboard and storage</strong></summary>

Choose **Settings → Interface language** to override the system language without affecting profiles. The interface is available in English, French, Spanish, Portuguese (Brazil), Simplified Chinese and Arabic. A manual choice is stored in SixLauncher profile state with English as fallback. Arabic switches the layout to right-to-left while engine logs and native setting values stay unchanged.

Use **Q** and **E** to switch tabs, the arrow keys to navigate and adjust settings, **Enter** to confirm and **Esc** to return home. On Windows, **LB** and **RB** with the D-pad work on an XInput controller. The same shortcuts stay active in every language, including the mirrored Arabic layout.

Base engines live in `apps/`. Profiles, imported builds, backups, save archives, safety backups, journals and history live in `data/`. Each engine keeps active saves and caches in its own data folder. Portable Windows installs work when either folder sits beside the executable. For an upgrade from version 2, keep those folders and extract version 3 alongside them.

</details>

<details>
<summary><strong>Package a self-contained build</strong></summary>

Release builds produce one compressed, self-contained executable per platform. The portable archive also includes both licenses, the default selector and the empty `apps/` and `data/` folders. The Windows x64 script builds, smoke-tests and packages the launcher with the .NET 10 SDK and Python 3.12.

```powershell
./package-windows.ps1 -Version v3.0.6
```

For a standalone build, run `./build.ps1` for Windows x64 by default or use `-DebugBuild` during development. To package another target, set the runtime and version in PowerShell and pass them to the packaging script.

```powershell
$rid = 'linux-x64'
$version = '3.0.5'
./build.ps1 -Runtime $rid -Version $version
python package.py "dist/compact/$rid" $rid $version
```

[package.py](package.py) writes the archive and SHA-256 checksum to `dist/`. Run the extracted executable with `--smoke-test` in a desktop session. On macOS, look inside `SixLauncher.app/Contents/MacOS/`. The [release workflow](.github/workflows/release.yml) builds all five targets and prepares a draft release for version tags.

</details>

## Building from source

Install the .NET 10 SDK and run these commands from the repository root in a graphical desktop session.

```sh
dotnet run --project SixLauncher.csproj -- --smoke-test
dotnet run --project SixLauncher.csproj
```

The built-in smoke test uses mock engines, so you can run it without game files. It checks all eight screens at five widths, verifies the six language catalogues, switches languages without losing the active profile, exercises the right-to-left Arabic layout and keyboard navigation, reloads saved state and imports a ZIP.

## Contributing

- **Reproduce a bug.** [Open an issue](https://github.com/lambirou/six-launcher/issues/new) with the launcher version, operating system, architecture, engine build, steps to reproduce and expected versus actual behavior. Remove personal paths from logs and screenshots.
- **Test keyboard navigation.** Try a compact window. For layout issues, include a screenshot, window dimensions and display scaling.
- **Work on a macOS or Linux adapter.** Check paths, working directory and launch arguments. Document whether gameplay starts, what the logs report and whether the same profile loads after restarting.

| Directory | What lives here |
| :--- | :--- |
| [src/Core](src/Core/) | Engine catalog, hardware detection, profiles and archives |
| [src/UI](src/UI/) | Shared pages and actions |
| [src/Locales](src/Locales/) | Embedded interface translations for the six supported languages |
| [src/Avalonia](src/Avalonia/) | Desktop interface and [smoke test](src/Avalonia/LauncherSmokeTest.cs) |

Create a branch in your fork and open a focused pull request. Describe the problem and how you tested the change. Include before-and-after screenshots for visual changes. Keep engine packages, game files and personal data out of the repository.

## License

SixLauncher is licensed under the [GNU General Public License v3.0](LICENSE).

The bundled Anton font is licensed separately under the [SIL Open Font License 1.1](src/Assets/Anton/OFL.txt).
