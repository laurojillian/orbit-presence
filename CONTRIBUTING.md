# Working on Orbit Presence

## Build and test

Use Windows x64, PowerShell and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run the build in a Windows desktop session for WPF tests. The first restore needs NuGet access. The project embeds its artwork, so the build does not need Python, a Discord account, a running Codex session or a signing key.

```powershell
git clone https://github.com/laurojillian/orbit-presence.git
Set-Location orbit-presence
.\Build.ps1 -Test
```

The executable is in `artifacts\win-x64` alongside the license files. Omit `-Test` for a build only. Running the EXE normally offers to install or update Orbit for your Windows user. It shares the same install location as the official build. Use a separate Windows account for installation experiments.

Tests use a temporary hook profile, a simulated Discord connection and synthetic examples. The suite also probes local desktop detection and session totals. The report under `artifacts` can include local usage and model information. Keep the report, settings, exports and hook data private. For a bug report, share the failing check and a minimal fictional example.

## What to edit

| Area | Entry points |
| --- | --- |
| App startup and WPF interface | [Program.cs](src/Program.cs), [Main.xaml.txt](src/Main.xaml.txt) |
| Desktop detection and hooks | [Desktop.cs](src/Desktop.cs), [Setup.cs](src/Setup.cs), [ActivityEngine.cs](src/ActivityEngine.cs) |
| Discord connection and cards | [Presence.cs](src/Presence.cs), [Layout.cs](src/Layout.cs), [Profiles.cs](src/Profiles.cs) |
| Statistics | [AccountUsage.cs](src/AccountUsage.cs), [HistoryTokens.cs](src/HistoryTokens.cs), [CodexLimits.cs](src/CodexLimits.cs) |
| Update verification and rollback | [Updates.cs](src/Updates.cs), [Upgrade.cs](src/Upgrade.cs) |
| Test runner | [Tests.cs](src/Tests.cs) and the other `*Tests.cs` files |

Keep pull requests focused. Include the steps you tested and a regression check for behavior changes. For interface changes use sample screenshots. Check the effect on private sessions and sharing defaults. Contributions are covered by the [MIT license](LICENSE).

## Discord and forks

[project.json](src/project.json) contains the public Orbit application ID and artwork host. A fresh installation starts with sharing off. Use **Discord** inside Orbit to opt in.

For a separate Discord identity, create an application in the [Discord Developer Portal](https://discord.com/developers/applications). Copy `src/project.json` to `src/project.local.json`, set the numeric `ApplicationId` as a string and set `ApplicationName`. Rebuild to use your override. Keep tokens and secrets out of both files. A blank ID creates a local preview build.

For your own GIF host, serve the contents of [docs/assets](docs/assets) over HTTPS and set `AssetBaseUrl`. For static images use the corresponding file names without extensions as Discord asset keys.

Independent distributions should change the repository and public verification key in [Updates.cs](src/Updates.cs) to use their own signed updates. The default updater trusts Orbit releases. Choose distinct installation paths, startup entries, hooks and single-instance names if you want to run alongside Orbit.

## Artwork

[art.py](art.py) draws the icons and GIFs with Python and Pillow. To regenerate from the repository root, run `python art.py` for Orbit Original and `python art.py --packs` for the other eight packs. These commands overwrite files in `src/Assets`. Review your changes, then copy changed GIFs to `docs/assets` so previews and Discord match. [OrbitArt1024.cs](tools/OrbitArt1024.cs) is an optional Windows renderer for the five original static images. It accepts a destination folder and a proof PNG path.

## Check a release

Download the EXE and its adjacent `.sig` file from the same GitHub release. From a trusted copy of this repository, run PowerShell 7 with the expected release tag. The script reads the files without launching Orbit.

```powershell
.\tools\Verify-Release.ps1 -Executable .\OrbitPresence.exe -Tag v0.9.2-beta.1
```

[Sign-Release.ps1](tools/Sign-Release.ps1) is for release maintainers. It signs the built executable with a matching 3072-bit RSA private key protected by Windows DPAPI for the current user, verifies the result and writes SHA-256 checksums. Keep the key outside the repository. The signature belongs to the Orbit updater and is separate from Windows Authenticode.
