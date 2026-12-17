# Repository Guidelines

## Project Structure

Both desktop interfaces compile `src/Core/` (engine discovery, hardware detection, profiles, and archives) and `src/UI/` (shared pages and actions). Keep framework-specific code in `src/Avalonia/` for version 3 or `src/WPF/` for the legacy Windows launcher.

Store icons, images, and fonts in `src/Assets/`. Register new embedded Avalonia assets in `SixLauncher.csproj`. Keep local engine packages in `apps/` and personal state in `data/`. Never commit these files or game binaries.

## Build and Run

Run commands from the repository root. For Avalonia, install the .NET 10 SDK and use a desktop session.

- `dotnet build SixLauncher.csproj` compiles the Avalonia launcher.
- `dotnet run --project SixLauncher.csproj` starts the interface.
- `dotnet run --project SixLauncher.csproj -- --smoke-test` runs the built-in desktop checks.

For WPF on Windows, run these commands in order. The first builds `dist/six-launcher.exe`. The second tests that executable with temporary fixtures.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Sprint.ps1
```

## Coding Style

Use four spaces in C# and place braces on separate lines. Use PascalCase for types and methods and camelCase for parameters and locals. Follow the partial `Launcher` class organization in Avalonia. Put layout changes in `LauncherLayout.cs` and dialog behavior in `LauncherDialogs.cs`. Match surrounding formatting. The repository has no dedicated formatter or lint configuration.

## Testing Guidelines

Run both suites when changing shared code. Neither requires a game installation. The Avalonia smoke test exercises eight screens at three widths using four mock engines, reloads state, and imports a ZIP.

Add regression checks with `Require` in `src/Avalonia/LauncherSmokeTest.cs` or `Assert-Sprint` in `tests/Sprint.ps1`. Give each assertion a failure message identifying the expected behavior. There is no numerical coverage threshold.

## Commits and Pull Requests

Follow recent history with a lowercase prefix and an imperative summary, such as `fix: keep page titles visible at compact widths`. Other common prefixes include `feat:`, `docs:`, and `chore:`.

Open a focused pull request from a branch in your fork. Describe the problem, link related issues, and list checks performed. Include before-and-after screenshots for visual changes. For layout issues, report window dimensions and display scaling.