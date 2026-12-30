<div align="center">
  <img src="docs/showcase/cover.png" width="640" alt="Orbit — Your AI activity, in motion.">
  <h1>Orbit Presence</h1>
  <p>Open-source Discord Rich Presence for ChatGPT and Codex on Windows.<br>Preview each card locally and choose what your friends can see.</p>
  <p><a href="https://github.com/laurojillian/orbit-presence/releases/download/v0.9.3-beta.1/OrbitPresence.exe"><strong>↓ Download for Windows x64</strong></a> &nbsp; · &nbsp; <a href="https://github.com/laurojillian/orbit-presence/releases/tag/v0.9.3-beta.1">Release notes &amp; checksum</a> &nbsp; · &nbsp; <a href="docs/Guide.md">User guide</a></p>
  <p><a href="src">Source code</a> &nbsp; · &nbsp; <a href="CONTRIBUTING.md">Build and contribute</a> &nbsp; · &nbsp; <a href="LICENSE">MIT license</a></p>
  <sub>0.9.3 Beta 1 &nbsp; · &nbsp; 166 MiB &nbsp; · &nbsp; .NET 10 included &nbsp; · &nbsp; Discord sharing starts off</sub>
</div>

## Watch a Codex session unfold

Orbit runs in the Windows tray. When Codex goes from thinking to editing files to running tests, your Discord activity can follow along. Between turns, Orbit can rotate through a timer, token counts or milestones.

<div align="center">
  <img src="docs/assets/thinking.gif" width="82" alt="Thinking"> &nbsp;
  <img src="docs/assets/editing.gif" width="82" alt="Editing files"> &nbsp;
  <img src="docs/assets/terminal.gif" width="82" alt="Running a command"> &nbsp;
  <img src="docs/assets/testing.gif" width="82" alt="Running tests"> &nbsp;
  <img src="docs/assets/completed.gif" width="82" alt="Response complete">
  <p><sub>Orbit Original &nbsp; · &nbsp; <a href="docs/index.md">Explore all nine packs and 189 GIFs →</a></sub></p>
</div>

![Orbit simulator, dashboard, artwork, community presets and analytics](docs/showcase/tour.gif)

*15-second tour with sample data. [View the still screenshots](docs/Tour.md) or try a card in Orbit’s Live simulator.*

## New in 0.9.3 · Codex limits

Keep your remaining allowance in view while your activity changes. Open **Discord → Codex limits** and choose **Dashboard only** for a private view or **Pinned text** to show percentages on every Codex card. For example, `5h 82% left · Week 68% left`. Orbit only shows the windows Codex reports. This feature starts off.

[See a sample dashboard](docs/Tour.md#check-your-remaining-allowance) · [Compare all five display options](docs/Guide.md#codex-limits)

## Get started

1. **Install Orbit.** Download [OrbitPresence.exe](https://github.com/laurojillian/orbit-presence/releases/download/v0.9.3-beta.1/OrbitPresence.exe) and compare its SHA-256 with the [release checksum](https://github.com/laurojillian/orbit-presence/releases/tag/v0.9.3-beta.1). This beta has no Windows Authenticode certificate, so Windows may show an unknown publisher warning. Confirming installation adds Orbit to your Windows account and enables startup at sign-in.
2. **Preview locally.** Open ChatGPT Desktop or Codex, then check **Dashboard**. Try **Presence editor → Presets → Community** and open **Live simulator**. Review **Appearance** and **Privacy center** before sharing.
3. **Choose whether to use Codex hooks.** When it finds a Codex profile, Orbit registers 12 local commands for detailed actions. Review the entries ending in `OrbitPresence.exe --hook` in **Codex → Settings → Hooks** before trusting them. Basic detection works without approval.
4. **Go live when ready.** Open Discord Desktop, allow activity sharing in Discord, then enable **Discord → Share activity on Discord** in Orbit and click **Save**. You do not need a Discord developer account, bot token or server invite.

Already running Orbit? Save your drafts and quit Orbit from the tray before starting the new EXE. Upgrades preserve sharing preferences. [Updates and recovery](docs/Guide.md#update-orbit)

## Choose what stays on screen

| Mode | During a Codex turn |
| --- | --- |
| **Live Activity** · default | Keep the current action and GIF visible. Resume cards between turns. |
| **Balanced** | Show the action first, then rotate through your cards. |
| **Statistics** | Keep cards rotating, with priority for approvals and completion. |

Change modes under **Presence editor → Rotation**. **Dashboard → History** shows recent events, your selected GIF and the last update Discord acknowledged. Rapid actions can be combined. Orbit infers some thinking phases from the desktop busy indicator.

### Start with a preset

| Built-in preset | What it shows |
| --- | --- |
| [Quiet focus](presets/Quiet-focus.json) | Current activity and elapsed time |
| [Build log](presets/Build-log.json) | Model, session tokens and input/output |
| [Weekly pulse](presets/Weekly-pulse.json) | Active time and daily, weekly and monthly usage |
| [Record book](presets/Record-book.json) | Streaks, token records and longest turn from your profile |

Presets change cards and timing. They leave sharing permissions and highlights in place. In **Artwork packs**, custom symbols appear in amber and always follow the pack you select for that profile.

## Privacy and limits

- **You control sharing.** Pause from the tray, hide a project, use an alias or turn on streamer mode. Project names are hidden on fresh installs. Pause for confidential work, since temporary chat detection can vary by desktop version.
- **Check the numbers before sharing.** Local daily and weekly totals come from session history on this PC. Profile totals can cover a different period or other devices. These figures overlap and can include private sessions.
- **What leaves the PC?** Orbit passes two text lines, optional artwork, an optional timestamp and optional limit buttons to Discord Desktop. It does not include prompts, replies or raw commands in these fields. Custom text is visible as written. [Data sources and controls](docs/Guide.md#what-orbit-can-see)
- **Platform support.** This beta targets Windows x64, ChatGPT Desktop and Codex Desktop. Detection recognizes English and German controls. The app interface is in English. Browser sessions are outside this beta.
- **Updates and removal.** Automatic update checks are optional. Orbit verifies a detached signature for in-app updates. **System → General → Remove integration** removes startup and Orbit hooks while leaving local data in place. [Removal steps](docs/Guide.md#remove-the-integration)

## Help improve the beta

[Report a bug](https://github.com/laurojillian/orbit-presence/issues/new?template=bug_report.yml) &nbsp; · &nbsp; [Suggest a feature](https://github.com/laurojillian/orbit-presence/issues/new?template=feature_request.yml) &nbsp; · &nbsp; [Troubleshooting](docs/Tour.md#troubleshooting)

Issues are public. Use fictional examples and omit session logs, settings, credentials and identifying details.

## Build from source

On Windows x64 with the .NET 10 SDK, open PowerShell in the repository root and run the following command.

```powershell
.\Build.ps1 -Test
```

The script publishes a self-contained `artifacts\win-x64\OrbitPresence.exe` and runs the test suite without installing Orbit. The public Discord application ID is included. [Build instructions, test privacy and fork configuration](CONTRIBUTING.md)

### Which source do I need?

| Version | Where to start |
| --- | --- |
| 0.9.3 Beta 1 · Windows download | [Matching source](https://github.com/laurojillian/orbit-presence/tree/v0.9.3-beta.1) · [Source ZIP](https://github.com/laurojillian/orbit-presence/archive/refs/tags/v0.9.3-beta.1.zip) |
| 0.9.2 Beta 1 · previous version | [Matching source](https://github.com/laurojillian/orbit-presence/tree/b27e3fb394e26e4286d9068680801dcb7d0686c4) · [Source ZIP](https://github.com/laurojillian/orbit-presence/archive/b27e3fb394e26e4286d9068680801dcb7d0686c4.zip) |

Build the matching source with SDK 10.0.405 on Windows x64. Compare the SHA-256 printed by the script with the [0.9.3 release checksum](https://github.com/laurojillian/orbit-presence/releases/tag/v0.9.3-beta.1). For 0.9.2, use the linked commit because the original tag predates the source upload.

## License

Orbit’s code, original artwork, presets and documentation are available under the [MIT License](LICENSE). Keep the copyright and license notice with copies. Dependencies have their [own notices](docs/Notices.md).

<sub>Independent community project. No affiliation with OpenAI or Discord. [Third-party notices](docs/Notices.md)</sub>
