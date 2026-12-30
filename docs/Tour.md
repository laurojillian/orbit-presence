# A tour of Orbit Presence

[Download the Windows beta](https://github.com/laurojillian/orbit-presence/releases/tag/v0.9.3-beta.1) · [Full guide](Guide.md) · [Artwork gallery](index.md)

These screenshots use fictional data. The simulator illustrates a profile card. Discord controls the final layout, timing and animation playback.

## Preview a session

Use **Live simulator** to step through a playlist without sharing. Pick Codex or ChatGPT, select an activity and compare packs. The separate **Run live Discord demo** action sends sample cards to your actual Discord profile.

![Live simulator and sample Discord card](showcase/simulator.png)

## Follow activity

Open **Dashboard → History** to see a timeline of the selected Codex session. Compare the local artwork with the latest acknowledgement from Discord Desktop.

![Dashboard with recent activity and local artwork](showcase/activity.png)

## Check your remaining allowance

Under **Discord → Codex limits**, pick **Dashboard only** for a private view or **Pinned text** to keep the percentages on each Codex card. In this example, 82% of the 5-hour allowance and 68% of the weekly allowance remain. [See the display options](Guide.md#codex-limits).

![Sample dashboard with remaining Codex limits and pinned preview text](showcase/limits.png)

## Pick a style

Select a pack, then use **Activity** and **Symbol** to change an individual status. Amber labels identify custom symbols. Select any listed assignment to edit it or click **Reset** to return to the default.

![Artwork packs with two custom symbols](showcase/artwork.png)

## Try a community preset

In **Presence editor → Presets → Community**, select a sample and click **Load draft**. Check your fields and rotation before clicking **Save**.

![Community presets in the Presence editor](showcase/community.png)

## Understand token counts

Use **Analytics → Tokens** for local history. Cached input is part of input and reasoning is part of output. **Analytics → Profile** shows account data separately when available.

![Local usage breakdown and weekday heatmap](showcase/analytics.png)

## Troubleshooting

| Symptom | First check |
| --- | --- |
| The dashboard says **Mode unavailable** | Bring a supported English or German desktop conversation to the foreground. Check the detection switches in **System → General**. |
| Only generic Codex activity appears | Check **Appearance → Show detailed Codex activity**, then **System → General → Codex hooks**. Registration and approval are separate. |
| Discord shows nothing | Check both sharing switches, the Discord desktop connection, the active profile and any pause, streamer or project rules in **Privacy center**. |
| A GIF seems late | Compare the local file and acknowledgement in **Dashboard → History**. A short action can end before the next Discord update. |
| A custom symbol looks wrong | Open **Artwork packs**, check the selected profile, choose the amber assignment and click **Reset**, then **Save**. |
| Profile and local totals differ | Check the time zone, available local history and most recent profile refresh. Avoid adding the two totals. |

[Report a reproducible issue](https://github.com/laurojillian/orbit-presence/issues/new?template=bug_report.yml) with the version and steps. Keep sensitive data out of public reports.
