# Changelog

## v1.5.1 - 2026-12-29

- **Copy items & groups to another tab**:
  - Added **Copy to tab** submenu for individual tiles (including native and fallback context menus), folders, and multi-selection, keeping originals untouched on the source tab.
  - Added **Copy group to tab** submenu for groups, cloning the group with its styling and member tiles shifted into the best free slot on the target tab.
  - Added recursive `ShortcutItem.Clone()` and `TileGroup.Clone()` helpers; unified move/copy logic to avoid duplicating placement code.
  - Added translations for the new menu items across all supported languages (EN, RU, DE, ES, FR, IT, JA, PL, PT, ZH).
- **Group deletion confirmation dialog**:
  - Deleting a group now opens a themed 3-option confirmation dialog: **Delete group only** (default, keeps shortcuts on the grid), **Delete with shortcuts** (removes the group and tiles inside its bounds), and **Cancel**.
  - Added translations across all supported languages and proper `using` disposal for dialog fonts.
- **Tests**: expanded the automated test suite to **1028 checks** (x64 & x86).

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.5.0...v1.5.1

## v1.5.0 - 2026-12-26

- **Major performance, memory & disk I/O optimization (Stages 1–4 + CPU/MEM/Disk pass)**:
  - Fixed GDI/COM/HRGN leaks across controls, icons, and shell helpers (`GdiRegion` helper, ref-counted shared bitmaps with LRU byte budgets: 12 MB icon cache / 6 MB media thumb cache, idle cache trimming when hidden in tray, lazy tab rendering capped to 3 cached tabs).
  - Reduced disk I/O and CPU churn: in-memory `iconcache\` file index, debounced atomic XML/settings/history saves, skipping Deflate in `ZipWriter` for already-compressed media/archives, cached group layouts/brushes/pens guarded by `GroupLayoutVersion`, zero-allocation buffer reuse in pixel scanners, hex lookup table for cache keys, `HashSet` media extension checks, and skipping virtual tile paths during rebuilds.
  - Restored crisp `HighQualityBicubic` icon scaling at rest (with `Bilinear` only during active drags) and large folder child icons; changed failed icon retry schedule to **1 min / 15 min**.
- **Shortcut chain dialog & "Open containing folder" mode**:
  - Added **Open containing folder** mode setting in **Settings → Folders** (`Tile file in ico\`, `Source shortcut (skip ico\)` [default], `Final target file`).
  - Added **Shortcut chain...** menu item (4th from end on tiles, folders, and popup tiles) with a COM-free MS-SHLLINK parser (including `HasLinkTargetIDList`, `LinkInfo` Unicode/ANSI + suffix, and launch arguments). Clicking any row closes the dialog and reveals that location in Explorer; hovering shows full path and full arguments.
- **Groups & tab moves**:
  - Added **Move group to tab** submenu for groups; moved groups pick the highest free slot across all columns (or move cleanly below existing content without overlapping), and scroll range extends automatically over overflow content.
  - **Create Group** places new groups near the clicked cursor position (falling back to nearest free cell).
  - **Move to tab** for shortcuts preserves original `(GridX, GridY)` if all fit cleanly (avoiding existing items and groups, including empty groups); otherwise packs them below existing content.
  - Default group border width set to **2 px** across `Settings`, `TileGroup`, and `GroupStyleDialog` reset.
- **Popup folder width & Search fonts**:
  - Added global **Popup width (cols)** setting (`1..12`, default `4`) in **Settings → Folders**.
  - Split **Search fonts** into its own section in **Settings** with size (`6..24`), color, and font family for both search box and results list; fixed search row height calculation so the search field never overlaps the top of the icon grid.
- **Reliability & Windows fixes**:
  - Raised the taskbar (`Shell_TrayWnd` / `Shell_SecondaryTrayWnd` on the matching monitor, respecting auto-hide) when summoning Tilettes over a borderless fullscreen window via **Win**.
  - Fixed **Win** key handling while `SettingsForm` or `ShortcutChainDialog` is open (without disrupting hotkey capture or native Win32 common dialogs).
  - Rejected blank, faint-shadow, speck-only, and flat white/black folder previews/icons with automatic disk-cache cleanup and guaranteed fallback to the standard folder icon.
  - Guarded `MoveToCurrentDesktop` in Mini Explorer reopen paths behind `MoveToCurrentDesktopOnShow`; fixed `E_NOINTERFACE` spam, `ApplicationActivationManager` caching, `ArgumentException` on search list font creation, search clearing on last-tab show, and drag focus-loss clamping.
- **Tests**: expanded the automated test suite to **976 checks** (x64 & x86, including golden optimization guards, integration tests, UI layout checks, and static handle checks).

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.4.2...v1.5.0

## v1.4.2 - 2026-12-23

- **Non-elevated Mini Explorer console & external console presets**: when Tilettes runs as Administrator, Mini Explorer's embedded shell now runs through a non-elevated `--console-host` helper via named pipes (`CreateProcessWithTokenW`), and external consoles launched on `Ctrl+click` (LMB/RMB) or Mini Explorer's **New window** button also launch without admin rights. Added presets in Settings (**Folders**) for **Mini Explorer**, **CMD**, **PowerShell**, **Windows Terminal**, **Total Commander**, and **Custom console...** with customizable `.exe` path, folder arguments (`%1`), inline existence status, and validation on Save.
- **Total Commander folder manager preset & safer `.lnk` folder detection**: added **Total Commander** preset for opening disk folders on left-click (`FolderOpenProgram`), preserved long/quoted INI values via `IniFile.ReadRaw`, and hardened `.lnk` folder resolution (`ResolveShortcutFolder` + `PanelSearch.ResolveTargetStrict`) so regular app/file/UWP shortcuts are never misclassified as folders and `D:\folder` paths never fall back to `D:\`.
- **Drag-and-drop when running as Administrator (UIPI)**: added `ElevatedDropTarget` using `WM_DROPFILES` + `ChangeWindowMessageFilterEx` so dragging shortcuts/files from non-elevated Explorer onto elevated Tilettes works without elevating Explorer.
- **Mini Explorer UI fixes**: eliminated hover flicker in `bookmarksList` and `fileList` using a Win32 screen-compatible memory DC that preserves sharp ClearType text.
- **Settings dialog polish**: removed `WS_EX_COMPOSITED` for smooth crisp text scrolling; prevented mouse wheel over `ComboBox`/`NumericUpDown`/`TrackBar` from accidentally changing settings while scrolling (open dropdowns keep normal wheel scrolling); unified and word-wrapped hover tooltips to prevent truncation; added a **Copy all settings** button at the bottom that copies all sections, values, and tooltips to the clipboard (handy for LLM lookup).
- **Tests & docs**: added the minimum+ unit test suite (`tests/TilettesTests.cs`, 108 checks), tiered test roadmap (`docs/TEST_PLAN.md`), and optimization plan.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.4.1...v1.4.2

## v1.4.1 - 2026-12-20

- **Non-elevated app launching when Tilettes runs as Administrator**: added `ShellLauncher` (`CreateProcessWithTokenW` using `explorer.exe`'s desktop token + `--shell-exec` helper) so all normal launches (tiles, folders, MiniExplorer, UWP fallbacks, URLs, and native context menu `open`) run with standard user privileges, while explicit **Run as administrator** (`runas`) triggers a real UAC prompt. Non-elevated Tilettes keeps its direct `Process.Start` path unchanged.
- **Bilingual keyboard-layout search**: added Russian/other layout ↔ English keyboard-layout search pairs in panel search.
- **Window edge grip fix**: stopped the top edge grip at `rightPanel.Left` so it never overlaps the minimize/close window buttons.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.4.0...v1.4.1

## v1.4.0 - 2026-12-19

- **Per-tab colors & backgrounds**: right-click any top tab to set its button color (`Tab color...`) and per-tab panel background color with transparency (`Background color...`).
- **Active tab highlight**: added `Active tab highlight (%)` in Settings (`0` = default) for stronger visual emphasis on the active tab.
- **Per-group styling & global group defaults**: right-click any grid group (`Background & frame...`) to customize background color, transparency, border thickness, corner radius, whether group background covers tile backgrounds, and title font (family, size, color, style, alignment). Added a dedicated **Groups** section in Settings with subtle default styling for new groups and a one-time creation hint dialog.
- **Immediate autostart & Admin task option**: raised Task Scheduler logon task priority (`4`, explicit `PT0S` delay) and moved registration off the startup UI thread; added an **"Install autostart task as Admin..."** button in Settings.
- **Bug fixes**: keep the main window open when clicking a folder tile with auto-collapse enabled; immediately repaint panel background when deleting a group.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.3.0...v1.4.0

## v1.3.0 - 2026-11-25

- **Redirect `.lnk` links in `ico\`**: adding a shortcut now creates a lightweight `.lnk -> .lnk` redirect instead of duplicating the shortcut file, keeping edits to the original shortcut in sync.
- **"Open shortcut location" context menu item**: added to tile, folder popup, search result, and past-search menus (localized in all 10 languages). Follows `.lnk -> .lnk` redirect chains to reveal the original shortcut's folder, or reveals the `ico\` shortcut when it points directly to a target file.
- **Migration script (`scripts/migrate-ico-shortcuts.ps1`)**: added an interactive read-only-by-default PowerShell script to inspect and migrate legacy byte-copied `.lnk` files in `ico\` into redirect links, with backups and rollback.
- **Corner clicks & docs**: ignore Start-corner clicks when covered by another window; documented the Win-key UIPI limitation with elevated windows in `README.md`.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.2.4...v1.3.0

## v1.2.4 - 2026-10-31

- **"Open containing folder" on a tile now lands where the real file lives**: every .lnk added to the panel is kept as the panel's own copy in the `ico\` folder, so revealing the tile path always opened that folder instead of the place the shortcut points at. The tile's shortcut is resolved first (the same three-source .lnk parse the search uses: the binary LinkInfo block, the raw-bytes scan and WScript.Shell) and the target's folder opens with the file selected. A shortcut whose target is gone still opens its target's folder when that folder exists; a shortcut that resolves to nothing local (a packaged-app pin), a dead link on a gone drive, a plain file or folder keep the old behavior. The bulk "Open containing folder" of a red multi-selection groups by the real folders too — ten shortcuts to the same app open one window, not ten, and building that menu only resolves shortcut targets through the session cache (the .lnk files themselves may be read on a first use in a session — no existence probes). A target on a network share is revealed without probing, so a dead share cannot stall the click.
- **"Run as administrator" in the search context menus**: the regular results and the "Past search" rows both gained the entry. It elevates the real target behind a shortcut (with the target's own folder as the working directory) instead of the panel's `ico\` copy, runs a batch file through an elevated `cmd.exe /c` in the batch's own folder (runas does not reach a .bat directly), honors the shortcut's own "Start in" working directory for the elevated launch too (a plain tile open already did), and a "No" in the UAC prompt stays silent. Folders, packaged apps, dead shortcut targets and shortcuts that resolve to nothing local are not offered it (for a shortcut that costs two local stats when the menu opens; network targets are never probed).
- The new entry ships in all ten languages.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.2.3...v1.2.4

## v1.2.3 - 2026-10-25

- **Past-search context menu**: right-clicking a row in the "Past search" block of the panel search now opens the same menu the regular results have — **Open**, **Open in Mini Explorer** and **Open containing folder** (a stored shortcut reveals its resolved target, so the real app/folder is shown) — plus a separator and **Remove from past search**, which deletes the remembered query → item pair from searchHistory.xml for good and drops the row from the open overlay; the entry never ranks or shows up in past search again (and the live-search boost for that pair is gone with it). Mini Explorer and Explorer open at the item's original folder — a file selects its entry, a folder navigates into it.
- **Fixed: the keyboard context menu of the search list never opened** — Shift+F10 / the menu key fell back to `IndexFromPoint(8,8)`, which with a section header first always hit the inert "Past search" header row; the menu now addresses the selected row instead, so keyboard users get the same row menus mouse users do.
- The past-search menu is fully localized: "Remove from past search" ships in all ten languages.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.2.2...v1.2.3

## v1.2.2 - 2026-10-12

- **Fixed: the window restored tiny (~100×100)** after it had been minimized with the title-bar button (or the ⇩/🖺 collapse): hiding and re-showing a minimized window loses the native restore rectangle, so every next summon surfaced the minimized placeholder instead of the real size, and repeated summons kept it broken. The panel now keeps its own copy of the last normal-state geometry — seeded from the startup bounds so even the first show after a hidden autostart has it, and blind to anything seen during a restore transition (the corrupted restore arrives clamped to the minimum size, which used to poison the memory and make every later show restore the tiny size on purpose). Before the window is shown, the corrupted native WINDOWPLACEMENT itself is rewritten with the remembered bounds, so the very first restore already lands at full size — no visible wrong-size phase; the bounds are also re-asserted into the native window on every show and on the taskbar-restore path (a corrupted restore is not always visible to the managed size cache, and a window that is still iconic must be force-restored before SetWindowPos can size it), with a late verification 0.4 s after each show catching anything that shrinks the window afterwards. The show dance logs its entering/leaving size, state and memory to log.txt, so a recurrence is diagnosable; the desktop-rehome (COM) recreate path is covered on every anchor setting too.
- **Faster startup**: the pre-show consolidation pass probed every recorded tile path with `File.Exists` — and read external .lnk files byte-by-byte — on the startup thread, which stalled on dead network shares and powered-off drives. String checks now decide first (already-consolidated and non-shortcut paths cost zero I/O), network sources are never probed or copied at startup, and the two heavy stages log their timing to log.txt for future diagnostics.
- **Icon cache keeps its working set**: the session icon cache cap went from 1000 to 4000 entries, and past the cap the oldest quarter is retired instead of wiping the whole cache — with more than 1000 icons the old full-clear thrash forced every tile icon to be re-stat'ed and re-decoded from the disk cache on every rebuild.
- **Media thumbnails get a session memory cache**: photo/video/folder previews (up to 256 px in popups) were decoded from the disk cache on every single request — every popup open re-read and re-decoded them all. A bounded memory cache (600 entries) plus a memoized "may this folder compose a preview" check and FIFO-bounded negative cache remove the repeated stats, folder enumerations and PNG decodes.
- **Cheaper path checks**: drive types are memoized per letter (GetDriveType was asked for every tile on every rebuild) and the cached "is this a directory" probe now checks its dictionary before the drive-type check.
- **No redundant disk I/O on the hot paths**: thumbnail/preview cache keys baked the file's mtime in, which cost a stat per media/folder tile on every rebuild (two for folders) before the session cache could answer — the mtime is out of the keys entirely now (previews are frozen, see above), so a warm rebuild touches no disk at all; the per-tile `File.Exists` checks for custom and type icons run only when the icon is not cached yet; the "is this a directory" cache retires its oldest quarter instead of a full clear; and an expired drive-type memo refreshes in the background instead of on the caller — a TTL miss can no longer re-probe a possibly-offline mapped drive on the UI thread, which was the likely source of the occasional seconds-long stall when expanding the panel. Tab renders now log their tiles / cold-icon count / synchronous milliseconds to log.txt, so a future stall is visible instead of felt.
- **Icons are pulled once, then served from the app's own cache**: the iconcache\ file name no longer bakes the target file's mtime in — any touch of the target used to orphan the cached PNG and force a re-extraction (plus a second PNG on disk). Existing cache files are migrated by renaming, so nothing re-extracts after the update. A tile whose target is gone (moved/deleted path, unplugged drive) keeps its last known icon instead of re-running the shell extraction on every rebuild. Paths that never had an icon are remembered across sessions in iconfail.txt next to settings.ini, with a lifetime probe budget per path: a missing target on a present drive is probed twice (the second check on the next start), a missing drive three times (retries after 5 and 120 minutes) — past the budget the path is marked dead and no session probes it again; the one exception is a path that died together with its drive: the drive actually mounting gets it a single re-check. The manual "Rebuild icons & paths" wipes the file and re-probes everything. Every attempt, the schedule step and a recovery are logged ("no icon extracted for X (drive missing; retry 2/2 in 120 min)", "icon recovered for X") — a path can log at most its probes, the death line and one recovery, so future log reads can tell scheduled retries from spam at a glance.
- **Custom and type icons stopped re-checking their source files**: custom icon paths and file-type icon paths were existence-checked at most once a minute for the whole session (hundreds of thousands of stats over a month for icons that change ~never). The session cache and the iconcache\ copy now answer first with zero probes — the existence check only runs when the icon is not cached yet. Custom image icons (.png/.jpg) are also copied into iconcache\ on first pull, so even an application restart no longer re-reads the source file; group tiles with custom icons stopped re-queueing their loader on every rebuild.
- **Photo/video/folder previews are frozen the same way**: the mtime is out of the thumbnail and video-frame cache keys, so a preview is generated once and served from the cache with zero metadata reads afterwards — a changed source file no longer auto-refreshes the preview. The manual "Rebuild icons & paths" regenerates all previews (it now also clears the in-session preview caches).
- **Fixed: a Start Menu folder denying access no longer wipes its mirrored tiles** — an UnauthorizedAccessException on GetDirectories/GetFiles used to turn the folder into an empty node, and the diff merge then deleted the branch's already-synced tiles as a "disappeared source". The merge now keeps such branches untouched and logs one short line instead of a stack trace; the next successful sync diffs the real contents in.
- **Help button**: the leftmost "?" button in the top-right action row opens a short help box (a plain system MessageBox — the simplest, most compatible dialog, re-fonted to a big 14 pt text via a temporary CBT hook that also re-fits the dialog to the measured text) covering the basics: tab creation and dragging a tab down to a new row, how to add a tile (edit mode on + drag a file or folder from Explorer), the three checkmark-button modes, the item types (regular item, folder, group — groups are edited only with the red checkmark) and the two Start-menu syncs. A settings checkbox ("Show the Help button in the panel") removes the button, and the button rows resize accordingly — min/max/close stay pinned to the corner.
- **Auto-collapse toggle**: a new ⇩ toggle in the same row (green when on, state kept in settings.ini) minimizes the panel window after any tile opens — drag, edit and red multi-select clicks are never affected. Tile opens inside folder popups collapse the panel too.
- **Always open at the position from settings**: a settings checkbox ("Always open at the position from settings", under Window Position) snaps the window to the saved X/Y on every open/expand, clamped into the work area. While it is on, dragging the window is temporary — untick, drag and tick again to re-anchor the position.
- **Startup tab fix**: the "open tab on show" switch could silently stop working after any tab rebuild (settings OK, tab add/delete/reorder, Start Menu sync) — disposed tab buttons left over from the previous build stayed in the button-by-tab dictionary, enumerated first, and their missing panels aborted the whole search. The dictionary is cleared on every rebuild now, and a missing/disposed match keeps the search going instead of aborting.
- **Full localization of the new UI**: the Help button and help box text (line by line), the ⇩ toggle tooltip, both new settings checkboxes with their tooltips are translated in all ten languages; the "Open tab on show" settings row gained its long-missing translations too ("Last used" and its tooltip were English-only since v1.2.0).

## v1.2.1 - 2026-10-08

- **Performance optimization:** completely eliminated system mouse cursor freezes during heavy UI operations (opening settings, right-clicking on tiles located on spun-down drives), and fixed thread pool exhaustion during background icon loading.
- **Start button capture:** fixed Start button click interception on secondary monitors in multi-monitor setups.
- **Startup tab:** the active search state is now correctly cleared when the panel is shown and a specific "open tab on show" is configured.
- **Search history:** past search queries are now correctly matched even if typed in the wrong keyboard layout, matching the behavior of regular searches.
- **Localization & Stability:** added missing translations for search limit fields and fixed a fatal startup crash caused by duplicate translation keys.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.2.0...v1.2.1


## v1.2.0 — 2026-10-07

- **Icon pipeline rebuilt**: folder tiles get their composed previews back (folders-with-folders included), media thumbnails extract on a dedicated STA worker thread instead of dying silently, and folder icons re-extract fresh so tiles paint sharp instead of blurred.
- **Faster search**: shortcut resolution no longer pays a WScript.Shell COM activation per item — a binary .lnk parser plus resolution caches do the job, so search stays fast with hundreds of tiles.
- **Smooth drags**: dragging a whole group or a red multi-select block repositions all its windows in one atomic batch with exposed-strip invalidation instead of per-frame full repaints — the stutter is gone.
- **Grid through groups**: the dashed grid now runs through tile groups; the body plate that covered it in a group's empty cells is gone, so the grid no longer looks erased where there are no tiles.
- **Ctrl+click on folder shortcuts** opens the mini explorer on shortcuts to folders too — the target folder is parsed straight out of the .lnk binary instead of opening a regular Explorer window.
- **Group auto-size rules**: the standard group keeps its auto width at 8 cells, grows downward by at most 2 rows per dragged tile, and never grows into the group below it — that group's 1-cell header stays free.
- **Groups act only in the red state**: frames, headers, dragging and the size menu exist only while the edit button shows the red checkmark; the normal mode has no group borders and no stale move cursor on a header.
- **Settings window**: opens instantly again (the icon queue pauses while the dialog is up) and stops flickering when resized smaller; the Ctrl full-name labels use a cached fitted font instead of allocating one per frame.
- **"Open tab on show"**: a new settings row pins the tab every panel show lands on — hotkey, start-button click, tray, taskbar-button restore, second launch and the first start — and the row itself now actually renders (it used to be silently missing from the window).
- **Opt-in desktop re-home**: moving the panel to the current virtual desktop on show became a setting (off by default — on systems without the virtual-desktop COM class the old re-home recreated the window on every show), and the welcome window now explains that groups can be moved and resized only with the red checkmark.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.1.5...v1.2.0

## v1.1.5 — 2026-10-06

- **Hover tooltips on small tiles**: tiles without a label band (every 1×1) always carry the name in the tooltip — the face shows only an icon, so the tip was the only place the name existed — and whitespace-only descriptions no longer produce an empty balloon.
- **Ctrl+right-click on folder tiles**: with the console command empty the mini explorer opens on the folder (the regular menu used to show); a shortcut to a folder resolves to its target — the target is parsed straight out of the .lnk binary, with a raw-bytes scan for shortcuts whose LinkInfo block is malformed, so resolution no longer depends on WScript.Shell.
- **Logging never disappears silently**: when log.txt is locked or read-only, the read-only bit is cleared and the write retried, then entries fall back to log2.txt with the reason recorded.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.1.4...v1.1.5

## v1.1.4 — 2026-10-06

- **Bulk actions in the red multi-select mode**: the right-click menu over selected tiles gains four items — "Description..." opens one dialog (titled "N selected", seeded from the first selected tile) and lands the text on every selected tile; "Size" carries the same 1×1–6×6 submenu a single folder tile has, applied to all selected (grid tiles are re-fitted into their cells); "Change Icon" picks one icon file and assigns it to every selected tile with the usual copy-into-ico consolidation; "Open containing folder" reveals where the selection lives — one Explorer window per distinct parent folder, so ten tiles from one directory open one window, not ten. Selected tiles now also carry a red checkmark badge (a red disc with a white check, scaling with the tile) in the top-right corner next to the red outline. All items reuse existing menu strings, so the ten languages are covered without new keys.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.1.3...v1.1.4

## v1.1.3 — 2026-10-06

- **"Sync user Start"**: a button in Settings (next to the Start Menu sync) and a "close & sync" answer in the first-start welcome window copy your pinned Windows 10 Start tiles — groups, sizes, positions — into a new ordinary tab ("User Start" / «Пользовательский Пуск»; running it again rebuilds that tab). The layout comes from one PowerShell call (`Export-StartLayout` + `Get-StartApps` in a single process, hard 20 s timeout because `Export-StartLayout` hangs forever on systems with a broken Start layer), tile targets resolve to native shortcuts when one exists (a Start Menu scan matches shortcuts by their AppUserModel ID), UWP tiles go through `shell:AppsFolder` paths the panel already launches and icons, Windows tile shapes map onto the square grid (small→1, medium→2, wide→3, large→4), and groups stack in their original order with collisions moved to the nearest free cell. Windows 11 (no tiles) answers with an explanation; pinned Edge sites and Start tile folders cannot be exported by Windows at all and are reported in the final count. No confirmation dialogs on the way: the button does its thing and the report tells what happened. Localized in ten languages.
- **Quieter backups**: a finished backup no longer posts a Windows notification — routine success toasts just piled up in the notification center. The zip name lands in log.txt; failures still warn (both scheduled and manual backups).

## v1.1.2 — 2026-10-06

- **UWP apps in the Start-menu clone on locked-down systems**: on machines where the shell serves an empty AppsFolder (Windows' own Get-StartApps comes back empty there too), the mirror's "Apps (system)" folder used to stay empty silently. When the shell view enumerates as empty, a registry fallback lists the per-user package repository instead — package family and AppId from the two registry layouts (the newer `Applications\<AUMID>` one and the legacy AppId-key one), display names resolved through SHLoadIndirectString, system-only packages and hidden `Global.*` entries filtered out — and log.txt now records why the shell view came up empty. Launches of the mirrored apps go through a three-step chain (the Windows 8+ ApplicationActivationManager COM, then plain ShellExecute, then an explorer.exe relay), each attempt logged, instead of a plain file open that cannot work for ACL-locked packaged apps.
- **UWP shortcuts survive the sync**: a .lnk whose target resolves to an empty string — how shortcuts to packaged apps resolve — was dropped as a dead link on every Start-menu sync, so copied Calculator/Alarms shortcuts never made it into the clone. An empty target now keeps the shortcut (launching it still works); only a shortcut naming a real missing file is filtered, and the mirror keeps skipping non-shortcut files exactly as before.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.1.1...v1.1.2

## v1.1.1 — 2026-10-05

- **Fewer antivirus false positives**: the console interrupt kills the shell process directly instead of spawning `taskkill /T /F`; the recon-style default bookmarks are gone (process list, ipconfig, netstat, IPv4 addresses, running services, tar); the show-time DWM cloak now wraps only freshly recreated window handles.
- **Platform exes**: releases now ship `Tilettes_x86.exe` and `Tilettes_x64.exe` instead of one universal AnyCPU build; `build.bat` produces the same pair.
- **Compact release pages**: a release's notes now carry only its own changelog section with a download hint on top and checksums, not the whole multi-page changelog.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.1.0...v1.1.1

## v1.1.0 — 2026-10-05

- **No more black flash on show**: showing the panel from a minimized state (hotkey, Win key, tray) used to composite its stale surface for several frames — a black block where the tiles go — until the first paint landed. Worse, on machines where the virtual-desktop COM class is not registered (0x80040154), the re-home to the current desktop falls back to recreating the window, and a freshly recreated window used to pop up unpainted. The whole show now happens off screen: the window is hidden first (so a recreation stays invisible), cloaked (DWM cloaking: invisible to the desktop, but alive and painting), shown and restored, force-painted synchronously with all its children, and only then uncloaked — plus one more full paint right after the uncloak, so a freshly bound DWM surface can never present black. The first frame on screen is already the finished panel. An already visible panel skips all of this (cloaking it would just blink), systems without DWM cloaking fall back to the plain show, and log.txt gains a one-line "Show:" diagnostic (recreate/cloak/paint ms) for this path.
- **Aura look**: back to the solid translucent fill — one uniform tint with a hard rounded edge, the way the Windows 10 Start tiles are tinted — instead of the v1.0.2 soft glow; the lightest available tint is lighter now (the transparency floor dropped to ~5% opacity), so the very light auras of that kind are reachable.
- **Aura dialog**: the slider's leftmost position is now "Value from settings" — the tile follows the global transparency setting again; the line under the slider and the live preview say so, and a "Standard value" button jumps there. Making the slider match the global value by hand no longer secretly stores "follow" — it keeps an honest override.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.0.2...v1.1.0

## v1.0.2 — 2026-10-04

- **Damaged data files**: if records.xml (or bookmarks, file-type rules, search history) cannot be read, the broken file is kept next to the exe as `<name>.broken-<date-time>`, a fresh default is created in its place, and the user is told once, briefly — a tray balloon when the icon is around, a small dialog otherwise; details go to log.txt. Save failures are logged now too.
- **Launch failures**: a tile whose file cannot be opened answers with a short localized notice («Cannot open "name"») — a tray balloon when possible, a small dialog otherwise — with the technical reason only in log.txt; the raw English "Error opening file" box is gone.
- **Aura transparency setting**: a global "Aura Transp. (%)" row in the settings changes the transparency of all auras at once; the per-tile aura dialog can still override a single tile (a value matching the global one stores no override). Old transparency values baked into aura colors migrate: the former default follows the global setting, any other keeps acting as that tile's own.
- **Softer aura**: auras are painted as a soft glow — strongest in the middle of the tile, melting to transparent at the rounded edge — instead of a hard-edged solid fill; the aura dialog's live preview shows the same.
- **Any-key hotkey**: the "Show window hotkey" field is now click-and-press: press any combination (a letter, digit, F1–F24 or Space, with Ctrl/Alt/Shift/Win) and it becomes the hotkey; Esc or the × button sets None.
- **Console on Ctrl+right-click**: a folder tile (in the panel and in the folder popup) opens in a console command from the settings — "%1" is the folder path, e.g. `wt -d "%1"`; empty = off (the regular context menu shows). The "Open folders with" hint now explains %1 explicitly, and the mini explorer's "Open in Explorer" honors the configured folder manager for directories.
- **Search limits**: up to 10 rows in the past-search block (was 8) and the 30 most relevant regular results (was 200).
- **Grid capacity**: extra rows below the grid go up to 500 now — tens of thousands of cells for one tab; overflow protection stays as the safety net.
- **Quieter Start Menu sync**: a sync that finds no changes no longer rewrites records.xml or rebuilds the whole panel (that was a multi-second UI hiccup once a day); search metadata is collected after the data reload instead of being thrown away; one COM object serves every shortcut of a sync instead of one per shortcut.
- **One universal exe in releases**: GitHub Actions ships only the AnyCPU Tilettes.exe (it runs as a 64-bit process on 64-bit Windows and as a 32-bit one on 32-bit Windows) with its SHA256 checksum; the x86/x64 variants are gone.

**Also new in this release:**

- **Tile aura**: every tile (and folder tile) can get its own translucent background color — right-click a tile → "Aura color..." — preset swatches, any custom color via the system picker, and a transparency slider with a live preview; multi-select applies one color to the whole selection at once.
- **Multi-select menu**: the red-checkmark mode gained "Move out of folder" (raise every selected tile one level) and "Aura color..." next to remove / move-to-tab.
- **Mini explorer tabs**: folders open as tabs inside the existing explorer window instead of overwriting its navigation (Ctrl+click, context menu and panel search alike); per-tab back/forward history, "+" opens a tab, middle-click or the tab context menu closes one, closing the last tab closes the window.
- **Bookmarks panel**: its width is adjustable by a splitter and remembered; command bookmarks show their display name with the command in a tooltip (a name is asked when saving a command); bookmarks reorder by drag-and-drop — drop below a group header to put an entry inside the group.
- **Console fix**: streaming commands (`docker stats`, progress bars) no longer flood the console — refresh frames (`\r`) update the last line in place, ANSI escape codes are stripped, runs of empty lines collapse, and a repeating plain-`\n` block (the `docker stats` table) is detected by its header and **redrawn in place**: the console shows one live-updating table like a real terminal; a new **Stop** button kills the running command's whole process tree and restarts the console.
- **Working directory on launch**: every launch path (tiles, search, folder views, the mini explorer, context-menu "Open") now pins the working directory the way a double-click in Explorer does — a `.bat` keeps finding the files next to it (`.env`, configs), an `.exe` its resources, and a shortcut's own "Start in" is respected (an empty "Start in" falls back to the target's folder); previously the child inherited Tilettes' own working directory, so scripts launched from the panel lost their surroundings.
- **Virtual desktops**: summoning the panel (hotkey, tray, Win key, a second launch) no longer drags the whole view back to the desktop the panel was left on — it re-homes itself to the desktop you are on before activating (a precise move through the public virtual-desktop COM when the system provides it, a window recreation where the component is missing); the same applies to a mini explorer left open on another desktop.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v1.0...v1.0.2

## v1.0 — 2026-10-04

First stable release — everything since v0.6.0-beta, briefly:

- **Welcome window redesigned**: a painted diagram (a folder, an .exe and a .lnk card → the tile grid) and a hint naming the corner checkmark as the add/edit toggle; the window re-measures every text, so no localization clips its lines (the long Russian ones included).
- **Search**: a typed query now shows two blocks — remembered past queries on top (real icons, kept between sessions, boosted) and regular results below, with captions and a divider; full duplicates collapse; wrong keyboard layout fixed (`руддщ` → `hello`); still no disk indexing — instant results over cached metadata.
- **Tiles & UI**: hold Ctrl for full untruncated tile names; redesigned tooltips (description + full paths, `.lnk` target included); photo/video previews are kept in an app-owned cache that survives system thumbnail eviction; a floating scrollbar pill on tab panels; extra scrollable tile rows below the grid; single/double click for opening tiles and results is now a choice; the version is shown in the settings window.
- **Mini explorer**: command bookmarks expand `%1` to the browsed folder (`wt -d "%1"` opens Windows Terminal right there, a seeded CMD group ships the example); switching tabs no longer hangs an open folder; the panel's own folder groups are excluded from search results.
- **Updates & integrity**: releases younger than 24 hours are not offered yet (antivirus cloud verdicts settle during the first day); releases carry `SHA256SUMS.txt`; full VERSIONINFO metadata in the exe.
- **Privacy**: the crypto wallets are gone from the app — supporting the author is one link to the GitHub donate section; still exactly one optional network call (the update check), no telemetry.
- **Fixes**: scheduled backups no longer pop a tray notification on success (a failure still warns); switching tabs resets scroll to the top; the settings dialog, fonts 14–20 layouts and the Start Menu mirror received smaller layout repairs.

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v0.6.0-beta...v1.0

## v0.6.0-beta — 2026-10-01

Performance and hardening release. Release assets are now plain exe files per CPU: `Tilettes.exe` (universal), `Tilettes-x64.exe`, `Tilettes-x86.exe`.

- **perf:** faster startup (lazy tab rendering, only the active tab is built), persistent icon cache (shell icons are extracted once per tile lifetime), search metadata collected once when an item is added; the mini explorer search field is disabled (code kept for re-enable)
- **network:** paths on network shares never block the UI thread — icons and .lnk targets resolve in background
- **fix:** an active skin now drives the light/dark palette everywhere — picking Mint no longer leaves dark windows; mint is the default theme, all fonts default to 14
- **first start:** on monitors with working area below 900px the default window and grid shrink proportionally to fit
- **hardening:** strong name, VERSIONINFO, explicit manifest, Win-key capture is opt-in — 0 detections on VirusTotal
- **build:** GitHub Actions attaches exe builds (AnyCPU/x86/x64) instead of a zip

**Full Changelog**: https://github.com/AlexNoVibe/Tilettes/compare/v0.5...v0.6.0-beta


