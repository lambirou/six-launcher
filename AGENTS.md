# Repository Guidelines

## Project Structure

Keep the repository free of game titles and their abbreviations, including in code, documentation, examples, paths, screenshots, and commit messages. Use generic labels and check screenshots before committing.

Avalonia is the desktop interface distributed on Windows, macOS, and Linux. Keep its framework-specific code in `src/Avalonia/`, engine and data logic in `src/Core/`, and shared pages and actions in `src/UI/`.

Store icons, images, and fonts in `src/Assets/`. Register new embedded Avalonia assets in `SixLauncher.csproj`. Keep local engine packages in `apps/` and personal state in `data/`. Never commit these files or game binaries.

## Build and Run

Run commands from the repository root. For Avalonia, install the .NET 10 SDK and use a desktop session.

- `dotnet build SixLauncher.csproj` compiles the Avalonia launcher.
- `dotnet run --project SixLauncher.csproj` starts the interface.
- `dotnet run --project SixLauncher.csproj -- --smoke-test` runs the built-in desktop checks.

## Release Archives

Every release archive must extract to a `six-launcher` folder containing the launcher files, `six-launcher.ini`, the `LICENSE` file, and the empty `apps/` and `data/` folders, as modelled by `dist/SixLauncher-Archive-Sample`. [package.py](package.py) builds those archives from a publish directory; `package-windows.ps1` publishes, smoke-tests and packages the Windows build.

## Coding Style

Use four spaces in C# and place braces on separate lines. Use PascalCase for types and methods and camelCase for parameters and locals. Follow the partial `Launcher` class organization in Avalonia. Put layout changes in `LauncherLayout.cs` and dialog behavior in `LauncherDialogs.cs`. Match surrounding formatting. The repository has no dedicated formatter or lint configuration.

## Testing Guidelines

Run the Avalonia smoke test when changing shared code. It requires no game installation and exercises eight screens at five widths using four mock engines, reloads state, and imports a ZIP.

Add regression checks with `Require` in `src/Avalonia/LauncherSmokeTest.cs`. Give each assertion a failure message identifying the expected behavior. There is no numerical coverage threshold.

## Commits and Pull Requests

Follow recent history with a lowercase prefix and an imperative summary, such as `fix: keep page titles visible at compact widths`. Other common prefixes include `feat:`, `docs:`, and `chore:`.

Open a focused pull request from a branch in your fork. Describe the problem, link related issues, and list checks performed. Include before-and-after screenshots for visual changes. For layout issues, report window dimensions and display scaling.
