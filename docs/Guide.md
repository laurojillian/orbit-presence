# Orbit Presence 0.9.3 · Public beta 1

Orbit is a Windows tray app that previews ChatGPT and Codex activity and can share it through Discord Rich Presence. The interface is in English. Desktop detection recognizes German and English controls. Browser sessions are outside the scope of this build.

[Get started](#get-started) · [Codex limits](#codex-limits) · [Activity](#live-activity-engine) · [Updates](#update-orbit) · [Analytics](#analytics) · [Privacy](#privacy-center) · [Profiles](#profiles) · [Artwork](#artwork-packs) · [Editor](#presence-editor) · [Removal](#remove-the-integration)

## Get started

[Download the beta](https://github.com/laurojillian/orbit-presence/releases/tag/v0.9.3-beta.1) · [Screenshot tour and troubleshooting](Tour.md)

To compare the checksum, open PowerShell in your download folder and run the command below. Compare the full result with the SHA-256 on the release page before opening the EXE.

~~~powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\OrbitPresence.exe
~~~

1. Run `OrbitPresence.exe` on 64-bit Windows. This build includes .NET 10. The detached update signature is separate from Windows Authenticode. This beta has no Authenticode certificate. After you confirm, Orbit installs for your account in `%LOCALAPPDATA%\OrbitPresence` and starts automatically at sign-in.
2. Open **Dashboard** to check which mode and model Orbit can see. The preview is local by default. You can close the window and reopen it from the tray icon. Right-click the icon to pause or quit.
3. Open **Appearance** to choose what can appear on your profile. The project name is hidden by default. If you enable it, a public alias can replace all project names. Set card timing under **Presence editor → Rotation**. Click **Save** to apply your changes.
4. If you use Codex, review the 12 Orbit entries in **Codex → Settings → Hooks**. Orbit registers them when it finds a Codex profile. Look for the installed executable followed by `--hook`. Reload Codex if needed. You decide whether to approve them. Basic detection and statistics work independently.
5. Open **Discord**, enable **Share activity on Discord** and click **Save**. Keep Discord Desktop running with activity sharing enabled. No token, secret or server invitation is required.

The preview shows the activity Orbit intends to send. Discord controls the final layout, application name and visibility. On the Discord tab, **Status artwork** shows whether Orbit sent a static image, sent a GIF link or received a media proxy reference from Discord. A proxy reference confirms that Discord accepted the image. Animation playback depends on the viewer’s client and settings.

## Codex limits

Go to **Discord → Codex limits**, select the 5-hour window, the weekly window or both, then click **Save**. This applies to every Codex profile. The default is **Off**.

| Display | What happens |
| --- | --- |
| Off | Orbit stops checking limits and hides the meters. |
| Dashboard only | You can see the meters in Orbit. The percentages stay off Discord. |
| Pinned text | Orbit puts remaining percentages first on the second line of each visible Codex card. Long card text may be shortened. |
| Link buttons | Other viewers can see the percentages as buttons. Both card lines stay intact. |
| Text + buttons | Combines pinned text and link buttons. |

Discord sharing must also be enabled for others to see the percentages. The buttons open [OpenAI’s public Codex pricing page](https://developers.openai.com/codex/pricing/). The links contain no account details. The colored bars appear in Orbit. Hover over a bar for the reset time in your Windows time zone when available.

When enabled during visible Codex activity, Orbit requests limits from the local Codex app server about every two minutes. It keeps the readings in memory and shows the percentage **remaining**. Your account may report only one window. If you see **Not reported**, that window stays off Discord. Missing or expired values never count as zero. Choose **Weekly only** if you only have a weekly allowance.

[View a sample dashboard](Tour.md#check-your-remaining-allowance)

## Live Activity Engine

Select **Presence editor → Rotation → Codex activity** and click **Save**. This setting applies to all profiles. Older installations start with **Live Activity**. Switching modes leaves your card layouts, artwork overrides, visibility settings and Discord sharing choices intact.

| Mode | While Codex is busy |
| --- | --- |
| Live Activity | Keep the current activity visible. Pause the card sequence and resume it when the action ends. |
| Balanced | With Smart rotation on, give actions a short lead, then continue the normal rotation. |
| Statistics | Keep rotating the selected cards and highlights without an action lead. |

Approvals, completion and interruptions retain priority across all three modes. If detailed activity is disabled, Orbit hides the individual tool categories. For a priority action, Orbit uses the enabled activity card for that mode or a generic activity label. ChatGPT keeps its existing rotation.

### Check the live status

Open **Dashboard → History**. Compare the local artwork with the last update acknowledged by Discord. **Pending** means that the current presentation differs from the last confirmation. **In sync** means Discord acknowledged the payload. This cannot tell when another person sees it.

The event list shows up to eight category labels and timestamps from the selected Codex session over the past five minutes. It stays in memory and clears on a session change or when activity is protected. The ordinary hook signal file still holds the most recent category. Hook events wake Orbit directly. Periodic checks cover missed file notifications.

A prompt signals **Thinking**. Between tools, Orbit can also infer this state while the desktop indicates a response is in progress. This is an estimate based on activity, with no access to private reasoning. Your artwork overrides apply to inferred states too.

Orbit allows a quick first image change and spaces out bursts. A more recent action can replace a pending one before Discord receives it. This keeps the presentation current without replaying a backlog. A tool call lasting a fraction of a second may appear only in History.


## Public beta 1

### Explore the community gallery

Open **Presence editor → Presets → Community**. Choose Quiet focus, Build log, Weekly pulse or Record book. The arrow shows the next sample. The four examples are curated locally and use fictional data. **Export preset** writes a portable Orbit JSON layout. **Load draft** replaces the cards and timing for the profile you are editing. Review the text and permissions, then use **Save**. Use **Import** for a layout someone shares with you.

Loading a preset leaves your existing permissions and smart highlights in place. Quiet focus limits the regular cards to activity and a timer. If you also want to hide other information, check Rotation, Appearance, active profiles and the Privacy center. Weekly pulse includes local history across sessions. Record book uses official profile fields when enabled. The simulator can play a loaded draft through Current cards.

### Update Orbit

For manual upgrades from earlier versions, save your drafts, quit from the tray, then open the new executable and confirm. Check the release checksum before running it. Orbit keeps a copy of the previous executable and backs up saved settings. Your Windows startup and Codex hook choices stay in place.

From this beta onward, **System → Updates** checks public GitHub Releases. Choose **Stable** for stable builds only, or **Beta** to include public betas. This build defaults to Beta and leaves automatic checks off. Save to persist a channel change. Automatic checks run when enabled, at startup and every 24 hours while Orbit runs. GitHub receives a standard request including the app version and network address. Orbit sends no session data in that request.

When a newer build is available, review its release notes, save drafts and choose **Install and restart**. The app downloads a Windows executable and a detached RSA-PSS signature. It verifies the tag and SHA-256 digest against the embedded release key before running the downloaded file. A missing or invalid signature prevents installation. If the replacement fails to start and exits before it signals readiness, Orbit attempts to restore the previous executable. A slow or unresponsive process is left running for manual inspection.

### Recover settings

Use **System → Updates → Back up now** to snapshot saved settings. **Restore** lets you select a local backup. It loads a draft with Discord sharing switched off. Inspect it and click **Save** to apply it. Your existing activity can remain visible until you save or pause. Settings backups contain aliases and privacy rules. Keep them private.

The Backups folder inside Orbit’s local data folder contains timestamped settings files and, after an update, the previous executable. For manual recovery, quit Orbit and copy the previous executable over the installed OrbitPresence.exe, then start Orbit. To recover from a damaged configuration that prevents startup, keep a copy of the current settings.json and restore a known good backup under that name while Orbit is closed. Check the saved sharing choices before restarting. Settings backups exclude analytics history, artwork, Codex data and Windows startup settings.

### Give feedback

Use **System → Changelog → Report a bug** to open GitHub. Include the Orbit version, Windows version, steps, expected result and actual result. Remove personal details and private project names. No report is sent automatically.


## Live dashboard

The four cards show local tokens today, this week, this month and in the last 60 seconds. Each bar covers one minute in the previous hour. The newest bar is on the right. Hover for exact values. The first read may take a few seconds. A dash means no reading. Partial history is labeled and cannot trigger local highlights. The dashboard compares today with the best earlier local day. Streak and eligible achievement progress use Profile and local measurements.

## Token analytics

Open **Analytics → Tokens** or **Token analytics** on the dashboard. Select any of the five periods. Input includes cached input. Output includes reasoning where reported. Orbit sums the recorded total independently and flags differences. Missing component data leaves a dash. The heatmap adds matching weekdays and hours in the reporting zone. Model and project rankings and the ten largest sessions use tokens within the selected period. Turn metadata takes precedence over the session model. Project assignments can fall back to working folders. Sessions without a usable label remain unassigned. Rankings stay on this PC.

The comparison row always covers the current day, Monday through today, and this month to date. Earlier periods use complete matching calendar dates including the same weekday or day number. Today can still grow. When the prior month was shorter the comparison ends on the last matching day. A missing or zero baseline leaves a dash. After three complete days the estimate adds the average per completed calendar day times the remaining dates to the current month total. It excludes any further usage today.

## Orbit Goals

Open **Milestones → Goals**. Enter whole numbers and select **Save**. Zero disables a goal. Defaults are 100 million tokens per day, 1 billion per week, 5 billion per month, a 30-day profile streak and 100 measured active hours since setup or reset. Only token targets can be shared, through a separate opt-in in the default profile.

## Orbit Wrapped

Open **Milestones → Wrapped**, choose a year and select Aurora, Afterglow or Ultraviolet. **Save PNG** writes a local 1800 × 1200 image. The filename includes the year, source and style. Orbit never publishes Wrapped.

**Profile** opens by default. Orbit sums the Work + Codex profile's positive daily readings for the selected year. The dates come directly from the account. The profile's lifetime total appears separately under the poster and can span several years. The monthly bars, peak, average, streak and heatmap use the same reported dates. The streak counts consecutive days within the year. Only public profile achievements with known dates are eligible. Missing history can affect the totals. A warning appears if all reported days combined disagree with the lifetime summary. If the profile is unavailable, refresh or choose Local.

**Local** shows available Codex Desktop history in the selected statistics time zone. This view includes private session totals, the model with the most tokens and dated public achievements. Longest session spans the first and last positive readings within that year, including breaks. The longest measured active period comes from Orbit tracking. The top named project is optional and hidden by default. Review before sharing. The two sources overlap. Orbit keeps them separate. Switching here leaves Analytics and Discord unchanged.

## Milestones

Open **Milestones → Achievements** for eight automatic unlocks. The app checks available account history and local data, including earlier periods. Hover for a date where one can be established. Changing accounts, deleting history or resetting measurements can change which achievements can be verified.

| Badge | Evidence |
| --- | --- |
| First Contact | One local Codex session |
| Token Millionaire | 1 million profile tokens |
| Billionaire | 1 billion profile tokens |
| Galactic Mind | 10 billion profile tokens |
| Unstoppable | A 30-day profile streak |
| Marathon | A single turn lasting at least ten hours |
| Night Owl | A local session start or measured activity between midnight and 04:59. Private. |
| Power User | 500 local Codex session starts |

Token unlock dates are reconstructed only when daily totals add up to the profile lifetime count. Marathon has no date in the profile response. The forecast divides remaining tokens by average use per reported day over the last 30 calendar days through the most recent reading. It needs at least three readings and a positive average. This is an estimate in reported days.

### Insights

Open **Milestones → Insights** or **Analytics → Insights**. Enter two inclusive dates as YYYY-MM-DD or choose a range. The token total, average and peak refer to those dates. The heatmap uses Monday as its first row and dims days outside the selection. Hover for exact values. Use the arrows to switch years.

Comparisons end on the latest reported date through the selected end date. Compare it with the previous day, the week from Monday with the same weekdays last week, and this month to date with matching days last month. Shorter months limit the comparison to their length. Hover over the rows to check coverage. Percentage changes describe reported sums and can be affected by gaps. Missing readings and zero baselines suppress the percentage. Records at the bottom cover the full available history.

### Smart rotation 3.0

Open **Presence editor → Rotation**. Enable **Official profile stats**, **Smart rotation 3.0**, **Rotate activity cards** and the action priority rules. Enable totals under Appearance. Choose your spacing and the minimum wait for each category. Set a category to Off to exclude it. These controls are global and remain outside imported layouts. Save to apply. Highlights require eligible Codex activity and regular cards. They use the default card duration and resume the regular sequence. Waiting, completion and idle rules take priority.

- **Progress** shows remaining progress toward a lifetime token milestone.
- **Records** covers streaks and a recent daily record. Near-record streaks, recent unlocks and fresh records can appear earlier, subject to their cooldown.
- **Weekly trend** uses the latest matching week-to-date comparison when both periods have readings and the baseline is positive.
- **Achievements** cycles through earned public badges. Night Owl stays private. Token privacy also hides the token goal, token records, weekly trend and token badges.

Open **Live simulator → Smart highlights** to preview all 13 highlights with sample data. The artwork picker includes Trophy, Streak flame, Launch, Diamond, Pulse star and Confetti for each of the nine packs. Custom hosting requires the new filenames as well. The command python art.py --awards regenerates the new animations.

#### Local highlights

Under **Presence editor → Rotation**, turn on Smart rotation 3.0, card rotation, action priority and totals. Enable token counts for token cards. The local switches are independent of official statistics and affect the default profile only. They are off on fresh installs. Local totals include earlier sessions and private usage. Only aggregate values appear. Regular cards resume after each highlight.

- Local daily and weekly records must beat the best prior period. Minimum wait is 10 minutes.
- Pace requires 100,000 tokens in the last five minutes and a three-minute wait between cards.
- Weekly change uses Monday through the current weekday against the same dates last week. Minimum wait is 10 minutes.
- A monthly milestone can appear on the date a new 1M, 10M, 100M or 1B step is reached. Minimum wait is 15 minutes.
- Token goals have a separate switch and a five-minute wait. Long sessions require the timer and two hours since detection. Minimum wait is 15 minutes.

### Codex history on Discord

Open **Presence editor → Rotation → Codex history** and choose **Add token card**. Review the draft, enable token counts and totals, then save. The Codex-only card uses {today_tokens}, {weekly_tokens} and {monthly_tokens} from timestamped history on this PC. Existing layouts using these fields now use the same history, including activity before Orbit was installed. Account fields with the profile_ prefix remain separate. Official profile highlights continue to use account readings.

The tray assistant refreshes applicable totals with the window closed. A card requiring local tokens waits for complete data. Orbit skips incomplete history instead of substituting account readings or the older observed counter. Activity, privacy rules, sharing and the active layout still determine what can appear. A blocked project can suppress live presence while still contributing to aggregate history later. Disable token sharing if your historical usage is sensitive.

### Orbit Recap

Weekly and monthly totals, bars, peaks and averages use local Codex history in the selected statistics time zone. The average covers days with token activity. An incomplete scan is marked **Partial**. The current streak and public achievement dates can still come from the account. Earlier periods use a local run. The profile view, official highlights and account CSV keep the original account data.

Use **Milestones → Orbit Recap** to select a week or month and browse the available history. **Save PNG** writes the displayed 1600 × 1000 image locally. Orbit never posts a recap. Review the image before sharing. It can include your token totals, local session count, current profile streak, time of day, measured duration and dated public unlocks. Earlier periods use the longest run of consecutive positive token readings within the selected period. Missing dates appear as dashes. A current period can be incomplete.

Orbit stores measured seconds per reporting hour with its daily aggregates starting in 0.6.0. Peak active hour uses only these measurements. If no hourly measurements are available, Top start hour uses local Codex session creation times. Historical active time cannot be recovered from tokens. Exported images exclude account identifiers, project names, paths, prompts, model names, aliases and private badges.

## Analytics

### Work and Codex profile

Open **Analytics → Profile**. The five cards show your current streak, longest streak, longest running turn in hours, minutes and seconds, lifetime tokens and peak daily tokens. Orbit displays these values directly from the signed-in Codex account. The peak date appears when a reported day matches the record. Streaks and lifetime values are independent of the date filter.

The daily chart opens on the latest month with data. Select another month from the menu or click a monthly bar. Hover over each day for the exact number of tokens. A dash means the account supplied no reading. Explicit zeroes have a small bar. The dates follow the profile calendar exactly and the latest reading may lag behind your reporting date. Monthly sums use only reported dates. The lifetime total can cover more activity than the available history.

**Profile → Export CSV** saves all available profile dates and token totals in chronological order. This export contains only the two columns profile_date and profile_tokens. Keep the file private.

Orbit asks the installed Codex desktop app for account usage when you open Analytics. It uses the experimental account/usage/read method through the local app server. Codex handles authentication and may contact OpenAI. Orbit does not ask for credentials. Keep Codex detection enabled and use **Refresh** after switching accounts. Orbit retries after two minutes on failure and refreshes every ten minutes while Analytics is visible. If the interface is unavailable, update and open the Codex desktop app, sign in and retry.

Orbit shares one in-memory account read between Analytics, Milestones, the editor’s live preview and eligible cards in the tray. Orbit releases that cache when no view or active rotation needs it. Pausing, streamer mode and disabling Codex detection stop new reads. Orbit keeps resolved values out of layout exports, settings, hook files and local tracking totals. The local statistics reset has no effect on your account.

### Statistics time zone

Open **System → General → Statistics time zone** and choose **Windows**, **UTC** or **Europe/Berlin**, then save. Windows follows your PC by default. UTC stays fixed year-round. Berlin follows daylight saving time. This choice controls the calendar for session starts, active time, observed daily tokens, Analytics, Milestones, Recap and date-based Discord statistics. The Windows clock, local scheduling rules and elapsed timers stay unchanged.

Orbit looks up the profile entry matching the selected calendar date. The profile supplies date labels without a time zone. Orbit cannot shift the underlying account activity between days. UTC is a consistent reference, with no guarantee that the profile uses the same boundary. A profile reading may also be incomplete while the day is in progress.

**Today** and **This week** show the reporting date and zone. Token timestamps use that zone. A repeated hour during a daylight saving transition includes both occurrences. Weeks start on Monday.

Orbit recalculates session dates from timestamps. For earlier active-time and token aggregates, it moves a single day only if the entire tracking window fits in one day in each zone. Otherwise earlier daily totals and their hour bins retain their original assignments. Choosing one zone consistently gives the most useful comparisons. Back up your data before changing zones.

### Tracking since

**Analytics → Overview** shows when Orbit began measuring active time on this PC. A new installation or a local reset records the start directly. For earlier versions, **setup estimate** uses matching creation times from the installation folder and its original artwork. The first detected activity can be later. When setup cannot be established, Orbit shows the earliest dated activity as a lower bound if available. Hover over the line or open **Sessions** to compare the start of tracking with local sessions, profile readings, active periods and hourly data.

On the first launch after upgrading, Orbit compares the old ChatGPT and Codex counters with the time already in daily history. It restores the difference to a date only when the available evidence points to one day and the duration fits. Uncertain balances remain in **All time**. Restored time already counts toward the daily, weekly and monthly values, including recaps. The active time tooltip shows the split. Earlier counters contain no hour, project or period information, so Orbit excludes restored seconds from those breakdowns and from period averages.

Orbit stores the migration marker alongside the daily totals in analytics.json. Restarts use this local history. A local reset clears the restored and undated balances and starts a new tracking period. Back up the entire data folder with Orbit closed if you move to another PC.

### Overview and local measurements

**All time** shows the Work + Codex profile lifetime total. When that total is unavailable, the card labels local history explicitly. Today, This week, This month and Last 30 days use local Codex Desktop history. Hover over the Tokens card for an exact count. The default chart shows hours for Today and calendar days for This week. **Sessions** counts new starts. **Active sessions** counts distinct main sessions with token use in the period, including chats started earlier.

Orbit reads timestamped usage in local main session logs. It assigns each increase to the time of the record, including cached input. It ignores repeated readings and keeps parallel usage records separate. Earlier activity can count even if Orbit had not been installed or was closed at the time. This is a usage total, not a billing estimate. Missing logs, deleted sessions, other devices, subagents and other products can affect comparisons. **Partial history** means Orbit could read only part of the data. A dash means the history is loading or unavailable. A measured zero is shown as zero.

The comparison line shows local tokens for All time and the profile count for shorter periods. **Selected session** covers that chat across all dates. These numbers overlap. Orbit never adds them together. The Profile tab and official streaks retain their account sources. The **Tokens** tab breaks down local history only. Branches contribute only new tokens. This can lower the old database sum. The All time chart defaults to monthly profile readings when available. Choose Codex history for the local timeline. The profile calendar can differ from local timestamps.

Orbit reads regular and Zstandard-compressed Codex session files on demand. A fork contributes new usage without inheriting the parent balance. File offsets and totals are kept in memory while needed by Overview, the live editor, Recap or an eligible Discord layout. Orbit never places session text, file names or chat IDs in a presence card or recap. Pausing, streamer mode and disabling Codex detection stop new history requests. Reading older logs can take a moment. Restoring a deleted session can change historical totals.

The chart menu also offers **Sessions**, **Active time** and **Orbit counter**. These local charts show the last 30 days in All time. **Sessions** lists exact profile and local totals separately, then shows local session, folder and selected chat statistics. **All time** active time includes measurements since the first setup or local reset, including totals recorded before daily tracking. Orbit cannot recover earlier active time from account tokens.

- **Session starts** come from the local Codex Desktop history. A session is counted once on its creation date. The 52-week heatmap always shows session starts.
- **Models and projects** show the four most frequent recorded labels in the selected period, ranked by number of sessions. A session reflects its last recorded model. A working folder name can stand in for a project. Empty labels are omitted. Different projects with the same label can appear together.
- **Observed tokens** measure increases in the local Codex total from the first reading of the day. The current day’s 0.4 counter carries forward. Weekly and monthly values can be partial, especially just after upgrading. The daily timeline starts with 0.5.0. Orbit does not assign a multi-day session’s lifetime tokens to its creation day.
- **Active time** counts measured foreground and response time for ChatGPT and Codex. Daily history and project timers start with 0.5.0. Sessions shows any time restored from earlier versions. Active periods restart when a session changes, after five minutes without activity, at midnight, on pause or when Orbit restarts. The average and longest times refer to active periods. Gaps without measurements are excluded.
- **Export CSV** on Overview or Sessions saves all available local daily totals, regardless of the visible date range. The file includes dates, Codex session starts, observed token counts, seconds per app, number of active periods and longest period in seconds. The final two columns identify restored ChatGPT and Codex seconds already included in the per-app totals. Empty fields mean the measurement was unavailable. The export excludes titles, paths, prompts, project and model names, aliases, identifiers and Discord data.

### Official profile cards in Discord

1. Open **Presence editor → Rotation**. **Add profile cards** appends three Codex cards to your draft without replacing your existing cards. You can also use **Presets → Official profile** to start a new draft with activity and the three cards.
2. On **Cards**, choose a line and click **Profile** to insert an individual account field. You can change the scope or duration of each card. Sample previews and the simulator use invented values. **Live** uses your account when allowed.
3. Enable **Official profile stats** under Rotation to allow real account fields across profiles. Turn on **Rotate activity cards** to show multiple cards. Review the draft, enable Discord sharing if needed and click **Save**. Importing a layout cannot turn on profile sharing.
4. Open **Privacy center → Protection** to inspect the most recent update acknowledged by Discord. To stop sharing account fields, turn off **Official profile stats** and save.

| Field | Account value |
| --- | --- |
| {profile_streak}, {profile_best_streak} | Current streak and record, including the day unit |
| {profile_lifetime_tokens}, {profile_peak_tokens} | Lifetime tokens and highest daily count |
| {profile_longest_turn} | Hours, minutes and seconds for the longest turn |
| {profile_today_tokens}, {profile_week_tokens}, {profile_month_tokens} | Sum of reported profile dates for today, this week from Monday, or this month |
| {profile_last_tokens}, {profile_last_date} | Most recent reported day and its count |
| {profile_peak_date} | Earliest reported date matching the daily record |

**All time in Discord** uses the profile total when the active rotation already shares {profile_lifetime_tokens} on an enabled Codex or Both card. During a profile outage the stock card is skipped. Otherwise the stock card is labeled **Local history**. Session counts always refer to this PC. Custom {lifetime_tokens} fields still use local history.

All official fields require Codex detection and the totals permission in Appearance. Token counts and dates also require the token permission. These fields use the signed-in Codex account. Shorter periods may be partial. Missing data skips the affected segment or card. The three profile cards publish only the five summary statistics. Smart rotation 3.0 can separately share derived progress and weekly changes when enabled. Historical dates and period totals require adding those fields yourself.

With sharing enabled and applicable cards, the tray assistant refreshes account data every ten minutes even when the editor is closed. **Analytics → Profile → Refresh** requests an early update. A failed read clears profile data and retries after two minutes. If you switch accounts, pause before switching and resume after signing in. The new cards use the existing smart rotation rules and default interval. Priority activities can interrupt the sequence.

### Additional local card fields

| Fields | Meaning |
| --- | --- |
| `{weekly_tokens}`, `{monthly_tokens}` | Local Codex history since Monday and since the first day of this month |
| `{today_time}`, `{weekly_time}` | Combined active time for both modes today and this week |
| `{streak}`, `{daily_sessions}` | Local run of days with new Codex sessions, and sessions started today |
| `{favorite_model}` | Most frequent last-recorded Codex model across the local history |
| `{project_time}` | Active time recorded for the current named Codex project since tracking began |

The new fields require the totals switch. Token, model and project fields also respect their respective privacy switches. Only active time applies to both app modes.

## Privacy center

**Protection** shows the last activity update acknowledged by the local Discord client, including both lines, the start timestamp if enabled, and the artwork reference. This in-memory preview clears on disconnect or removal. It cannot verify what another person currently sees.

- **Pause now** takes effect without Save. Choose 15 minutes, 30 minutes, one hour or Until resumed. You can also use the tray menu. The deadline survives a restart. Resume early from the sidebar.
- **Streamer mode** hides Discord presence and suspends active time. **Automatically hide when OBS or Streamlabs is open** checks for the local OBS or Streamlabs process every few seconds, including while idle. It does not inspect a recording or determine whether a stream is live. Both options start off. Click Save to apply. For sensitive work pause ahead of time. Detection and Discord updates can lag.
- **Projects** accepts an exact project or folder name or a full path including subfolders. Choose Block or Alias, click Add rule and Save. Adding the same target again replaces its rule. A block overrides aliases and manual profiles. A default or profile alias takes precedence over a project alias. Among matching project aliases the longest target wins. Project rules apply to Codex only. When Orbit cannot identify the current Codex session and rules are present, it suppresses sharing until the session can be checked.
- The local Codex database still includes historical sessions and usage for private projects. Blocking a project suppresses its live presence. It does not remove it from the historical totals or rankings. Avoid sharing aggregate cards if this would reveal sensitive information.
- **Local data** provides an export, the local data folder and a confirmed reset. Reset clears only Orbit measurements, including tracked time, project timers and daily token baselines. Existing Codex sessions and usage, profile settings, hook registrations and GIFs remain intact. Historical session starts therefore remain visible. Measurements start again with the next eligible reading.

Orbit stores daily aggregates and project timers in `analytics.json` in the local Orbit data folder. Project timers use a digest of the normalized display name. Rules and aliases are part of local settings. The pause deadline is kept in `pause-until.txt`. Keep these files private.

## Profiles

Open **Profiles** and select a profile on the left. Selecting a row edits a draft. The top right menu controls which profile runs. With **Automatic** selected, Orbit uses the first enabled rule that matches, then falls back to **Default**. The first launch keeps your previous settings in Default. All five starter rules start off. Enable the rules you want and click **Save**.

| Starter | Condition | Cards | Pack |
| --- | --- | --- | --- |
| Private | Codex project or folder named Private | Hides presence | Minimal |
| Night Shift | 22:00 to 06:00 local time | Minimal | Cosmic |
| Statistics | Codex session lasting at least 30 minutes | Statistics | Solar |
| Developer | Codex | Developer | Neon |
| Casual | ChatGPT, including the combined Chat and Work view | Minimal | Minimal |

Use the arrows to adjust priority. A matching enabled **Hide Discord activity** rule takes priority even over a manually selected profile. Manual selection otherwise ignores conditions, including the Enable rule switch. Return to **Automatic** to follow rules again. Saving applies all profile drafts together.

- **+ Add** copies the selected profile’s layout, artwork and field preferences. New rules are off. Orbit supports 16 named profiles plus Default.
- All conditions on a rule must match. A project field matches an exact Codex project or folder name, case-insensitively. A full local path matches that folder and its descendants. Paths stay local. Desktop session selection can lag, so pause Orbit before confidential work.
- **After (min)** measures the current detected session. A new Codex session, a mode change, closing the app or pausing resets the timer. Zero removes the delay.
- **From** and **Until** use 24-hour local time. Blank times cover the entire day. Overnight windows include the start and exclude the end.
- Open **Cards**, **Artwork**, **Privacy** or **Simulate** to customize a profile. The profile button at the top of each page selects the editing context. On Activity it shows the running profile instead. Default limits which fields other profiles can publish. A default alias takes precedence. Sharing, the custom GIF host and desktop detection are global.
- Rules and local folder paths stay in your settings file. Layout export includes just cards and timing.

## Live simulator

Use **Live simulator** to preview a Discord-style profile locally. Choose Current cards, any preset, or All presets. The simulator walks through enabled cards with available sample values. It bypasses priority interruptions to show the full playlist. Choose Codex or ChatGPT, select a simulated action, or let Auto activity vary the artwork. Use the playlist or the transport buttons to jump between cards. Speeds of 1×, 2×, 5× and 10× are available locally.

**Profile artwork** uses the profile pack and its overrides. Select a different pack in this menu for a temporary comparison. The simulator choice leaves saved artwork unchanged. The actual Discord app controls formatting, truncation and animation playback.

**Run live Discord demo** requires an active Discord connection and sharing. Confirm only after reviewing the cards. The demo publishes synthetic values, artwork and any literal text in your cards to your Discord profile. It omits the real project, alias, model, session data and profile name. The demo runs once at 1×. All presets uses 20 seconds per available card, six minutes and twenty seconds with all 19 Codex cards available. Other playlists follow card timing. **Stop demo**, leaving this page, hiding the settings window, saving or pausing ends it. Normal privacy rules still apply. The regular presence resumes automatically when eligible.

## Artwork packs

Under **Artwork packs**, use the status menu to compare all nine animations for a given action. Click a tile to select Orbit Original, Neon, Solar, Monochrome, Cosmic, Minimal, Supernova, Cyberpunk or Black Hole. Choose **Activity** to select a status, then **Symbol** to change its artwork. The selected pack supplies every GIF in the profile. Changing packs keeps the custom symbols and redraws them in the new style. Assignments from an older version that used a different pack return to the default symbol.

**Pack default** and **Custom symbol** show which GIF is in use. Custom entries appear in amber in the activity menu and in a list above the pack tiles. Select an entry to review it. Choose **Reset** for one status or **Reset all** for this profile. Click **Save** to apply.

Each pack covers 21 states. Enable artwork and animations in Appearance to use them on Discord. Static mode uses Orbit’s five original Discord assets. The built-in library is embedded for local use and hosted on GitHub Pages for Discord. Custom servers must provide the original filenames and prefixed versions such as `neon-editing.gif` and `cosmic-thinking.gif`.

## Presence editor

Under **Cards**, choose a card or click **+ Add**. The name is local. The two lines below it are the public text. Click the app selector to cycle through Both apps, Codex and ChatGPT. Drag a card onto another row or use the arrows. The switch beside Enabled excludes a card without deleting it. A layout can have up to 16 cards.

Select a line and click **+ Insert field**. Separate optional groups with a middle dot, for example `{model} · {reasoning} · {project}`. Orbit drops groups with unavailable fields and skips cards without usable data. A blank second line uses “Desktop session”. Orbit shortens long lines to 128 UTF-8 bytes. If no enabled card matches the app, Orbit hides the presence.

Click **Codex sample** to cycle through example data for Codex and ChatGPT and your current **Live** session. The preview shows the selected card independently of the rotation. It respects the switches under Appearance. Sample data stays local. Click **Save** to apply the draft. The curved arrow restores your saved cards and rotation.

| Fields | Values |
| --- | --- |
| `{activity}`, `{app}` | Current action and detected app mode |
| `{model}`, `{reasoning}`, `{project}` | Model, reasoning level and Codex project or alias |
| `{elapsed}`, `{tracked}` | Session duration and local tracked time for the mode |
| `{session_tokens}`, `{input_tokens}`, `{output_tokens}` | Current Codex session usage |
| `{lifetime_tokens}`, `{today_tokens}` | Local Codex lifetime total and token usage from today’s session history |
| `{session_count}`, `{today_sessions}`, `{folders}` | Main sessions, new sessions today and distinct folders |

The separate Orbit counter used for observed tokens in the local CSV and the Orbit counter chart starts with a baseline on each reporting day. Orbit stores the day, a running total and the last high reading in `daily-tokens.json`. Changes before the first reading are excluded. Updates between readings on the same day can include time when Orbit was closed. Database changes can affect this estimate.

**Presets** offers the Community gallery, Orbit classic, Minimal, Developer, Statistics and Official profile. **Export** saves the current draft as JSON with card names, literal text, placeholders and rotation settings. The file excludes resolved values, aliases from Appearance, connection details and privacy settings. Review any text typed directly into the cards before sharing a file or saving an imported layout. **Import** accepts Orbit layout files up to 64 KiB.

## Smart rotation

The default interval is 15 seconds and can be set between 12 and 60 seconds. Each card can override it with 12–120 seconds. Drag Duration fully left to inherit the default. Turn off rotation to keep the first available card between priority events.

In Balanced mode, Smart rotation gives new actions priority for 8 seconds by default. Rapid changes have a cooldown so longer tasks still show statistics. Changing GIFs keeps the card sequence intact. A pending approval or a completed response takes priority even when smart rotation is off. Orbit uses a matching activity card or a generic activity label. Priority timing starts at detection and Discord updates may lag.

With smart rotation on, a quiet background session shows Idle after 3 minutes and disappears after 15 minutes by default. Both delays start when the app is in the background without an active task. Set the hide delay to zero to keep the idle card. The switches under **System** can hide background or idle sessions immediately. Returning to the app or starting a task resumes sharing.

## What Orbit can see

- **Mode and model.** Orbit reads the mode switch and controls near the message box through Windows UI Automation. A combined Chat and Work view appears as ChatGPT. The model shown is the current selection. Automatic routing may use a different model for a particular response.
- **Background activity.** If the window is unreadable, Orbit may show “Mode unavailable” or keep the last confirmed mode in the background. Turn off **Show activity in the background** under **System** to limit sharing. Orbit suppresses recognized temporary chats, but some desktop versions may lack a reliable indicator. Pause Orbit for confidential work.
- **Statistics.** Orbit opens local Codex databases read-only. Totals cover main sessions identified as Codex Desktop, including matching archived sessions. They exclude subagents and older sessions without a recorded source. These totals may differ from account usage. Working folders are counted separately from projects. The selected session can lag behind desktop navigation.
- **Selected session.** Orbit reads usage records in the last 512 KiB of the selected Codex session log when counters change. Input includes cached input. Output includes reasoning tokens. A dash means the value is unavailable. The total can update before the breakdown. Individual ChatGPT chat token counts are unavailable.
- **Time.** Orbit estimates time since setup while the desktop window is in the foreground or generating a response. Paused time is excluded. The profile timer measures the current session. Tracked time can join the rotation after one minute.
- **Hooks.** Orbit receives events through standard input. Each signal file contains a category and is named after the session ID. Orbit classifies tool names and checks the start of shell commands for common test runners and debuggers in memory. It never writes raw hook input to its signal files. Only the signal from the selected local Codex Desktop session drives the detailed presence. The desktop selection can lag behind a session switch. Brief events may fall between updates. Events over 2 MiB are ignored. Orbit removes signals older than one day at startup.
- **Sharing.** Orbit sends the two activity lines, an optional image reference, an optional timestamp and optional limit buttons to the local Discord client. Chat text, commands and full paths stay on your computer. An enabled project name may reveal a working folder name.

## Detailed Codex activity

Under **Appearance**, turn **Show detailed Codex activity** off for a generic presence. This leaves registration intact. To remove the hooks, turn off **Enable Codex hooks** under **System** and save.

**System → General → Codex hooks** separates registration from actual delivery. A count of 12/12 means the commands are present. **Reception** and **Last event** report delivery across sessions, while **Dashboard** follows the selected session. If no events arrive, check **Codex → Settings → Hooks** and review the exact Orbit commands. Check a fresh Codex turn. Reload Codex if needed. Orbit never grants trust automatically.

**Thinking** appears after a prompt and can be inferred while the desktop indicates a response in progress. Test and debugger detection recognizes common launchers such as pytest, dotnet test, npm test and debugpy. Wrappers and hosted tools may not supply recognizable events. A command finishing does not imply a successful exit. Specific actions take priority over generic tool notifications. Post-tool labels last 3–4 seconds. Approval requests have a 90-second limit. Long operations expire after at most 150 seconds. **Response complete** is shown for up to 15 seconds after Stop. Interrupt and SessionEnd never trigger a success badge.

Animated mode supports 189 GIFs across nine packs. The five original static Discord assets cover all states when animations are disabled. Keep a custom artwork folder up to date with all 189 filenames.

## Remove the integration

Use **System → General → Remove integration** to turn off sharing, remove Orbit's startup and hook entries and quit. Orbit preserves unrelated hooks and backs up the existing hook file before changing it. Local settings and statistics remain in `%LOCALAPPDATA%\OrbitPresence`. You can remove this folder after Orbit exits if you no longer need its data.

[Third-party notices](Notices.md)
