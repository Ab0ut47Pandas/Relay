# Relay

Browse PC games and ROMs in one Windows library. Select a cover to see available platforms, achievements and launch options. Press **Ctrl+K** to search or try **On this day** to rediscover a game on its release anniversary.

**[Download Relay for Windows](https://github.com/Ab0ut47Pandas/Relay/releases/latest)** · [Install](#install-on-windows) · [Emulator setup](#emulator-setup) · [Gaming history](#this-day-in-gaming-history)

<!-- screenshots:start -->
## Screenshots

![Relay library with the Continue playing banner above a grid of Steam, GOG and Epic games](docs/screenshots/library.png)

| This day in gaming history | ROM library | Emulator setup |
| --- | --- | --- |
| [![Super Mario World release date and four video histories](docs/screenshots/history.png)](docs/screenshots/history.png) | [![ROMs by system with cover art and play buttons](docs/screenshots/roms.png)](docs/screenshots/roms.png) | [![RetroArch core list and PCSX2 download links](docs/screenshots/emulators.png)](docs/screenshots/emulators.png) |

*Select a screenshot to enlarge it. The screenshots show a sample library and playtimes. Games and artwork belong to their respective owners.*
<!-- screenshots:end -->

## Install on Windows

1. Download **Relay-0.12.0-Setup.exe** from [Releases](https://github.com/Ab0ut47Pandas/Relay/releases/latest). This build targets Windows 10 version 2004 or later and Windows 11 on x64. The installer is unsigned.
2. Close Relay and games using its shared Steam shortcut. Run Setup from your normal Windows account. Choose whether to add a desktop shortcut, then select **Install**. Setup adds a Start menu entry and includes .NET. It uses [Microsoft's Evergreen bootstrapper](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution) if WebView2 is missing, which requires internet access.
3. Open Relay. **Quick setup** shows the platforms found and lets you set a theme and cover size. Reopen it anytime from the gear beside your profile. Games, emulators, firmware, cloud libraries and accounts are not included. Sign in only to services you choose.
4. Install a newer version in place with the same procedure. To remove Relay, use Windows **Settings → Apps → Installed apps**. Setup keeps user data, existing user-created shortcuts, games and saves. These files can contain personal information. General library data lives in %LOCALAPPDATA%\RelayLibrary and binaries live in %LOCALAPPDATA%\Programs\RelayLibrary.

## Find the next game

- **Organize** on a game sets its play status, collections, visibility and preferred edition. These changes stay in your local profile. A hidden game can still appear in other contexts, such as achievements, transfers and other launchers.
- **Filters** in Library combines platform, installation state, collections, play status, favorite status, multiple copies and play history. Choose **Hidden** under Visibility to recover hidden games. Use **Save view** for up to 24 named combinations of filters, search and sort. A filtered view may show another edition when your preferred one fails its criteria.
- **Pick for me** draws an installed game from your current results. Only **Play** starts it.
- **Ready to install** finds titles for which Relay can send an install request. Choose the download icon by the filters to add up to 100 eligible games to the install list. **Start next** in Downloads requests one installation. Confirm any required choices in the original client.
- The gear beside your profile has six color schemes and three grid sizes. Changes apply immediately.

## This day in gaming history

Open **On this day** in the sidebar, or start Relay with `--history`. Relay picks a visible library game released on the same month and day in an earlier year. Choose **PC**, **ROMs** or **All games**, select another date, or use **Pick another**. The list groups editions that share a title and release date. A day without matches offers the next anniversary when available. Nothing launches until you choose Play.

**Game history** on a game's overview also works for games without an exact date. Use the pencil beside the date to add or correct it for that copy. **Reset** returns to the imported date. A local override survives refreshes.

Relay reads dates from Steam’s app cache and GOG Galaxy. **Release dates → Import release dates** downloads the [LaunchBox metadata archive](https://gamesdb.launchbox-app.com/Metadata.zip) once, currently about 110 MB, and builds a local index. The archive is discarded after import. Relay matches names on the same platform, skips conflicting dates and year-only records, and excludes common placeholder dates. No library list is uploaded. Dates are estimates for a particular platform, store or region and may differ from the original worldwide release. The calendar works offline once imported.

Opening history requests a public YouTube search for “history of” followed by the selected game's title and console or a video game development keyword. Relay previews up to four ordinary video results in search order, using the public search page and its thumbnails. No YouTube credentials are needed. Video links open in the default browser. Results may include lore, unrelated games or spoilers. If search markup changes or YouTube cannot return previews, **All results** opens the search directly. Successful responses are cached in memory for 30 minutes.

## Controllers and Steam Input

Open **Controllers**, or start Relay.exe with --controllers. Relay checks Windows gamepad and joystick interfaces when devices change. **Rescan** refreshes the list on demand. On a new connection, use the **Steam Input** notification in Relay or choose **Open Steam settings** on this page. Relay opens Steam only when you request it.

- **Controller setup** opens Steam’s Controller settings. Pick the right device under **Connected Controllers** and choose **Begin Setup** if offered. For generic HID pads, check **Show Advanced Settings → Enable Steam Input for generic controllers**. This option can affect multiple devices.
- **Per-game mapping** is available from a Steam game's details under **Steam Input** or from **Controllers → Configure**. Installed Steam games appear first. Search to include other Steam titles. In Steam, choose **Controller Configurator** to remap buttons. Use the game's **Override** menu for a per-game Steam Input setting. Launch through Steam to use its layout. A direct EXE launch can skip that profile.
- **Desktop and Guide shortcuts** are under **Show Advanced Settings → Non-Game Controller Layouts** in Steam. Steam manages layout saving, controller support and available controls. Relay does not assign profiles to ROMs or other stores automatically.

The Windows device list is independent of Steam's controller setup. Some receivers stay visible while the pad sleeps. A detected interface does not guarantee that Steam has a mapping for every button. Relay recognizes known native HID and XInput IDs for the GameSir G7 Pro 8K and 8BitDo Ultimate 2 Wireless, and lists the Keychron K10 HE keyboard's gamepad interface separately. Other devices can have more general labels. Ordinary device detection checks metadata only. Relay never changes controller firmware or overwrites Steam profiles.

### GTA VI analog test on this PC

Open **Controllers → Keychron K10 HE → Analog test** or use Relay.exe --analog. This experimental preset targets a specific local launcher and SDL version. The game launcher and hardware are separate requirements.

1. Close the game and VODKA launcher before applying a preset. Use cable mode and close Keychron Launcher. Open the test and press **Fn + P + C** to select the Gamepad profile. The keyboard's original profile during development was Profile 2.
2. Gently press each movement key. Watch the millimetre display and the Windows joystick dot. W should point up. If it points down, select **Reverse W/S**. A partial press should show an intermediate value. If only millimetres change, check Gamepad Analog on the keyboard. If WASD also types, the digital bindings may override analog movement.
3. Select **On foot** for analog movement on the left stick, or **Driving** to put A/D on steering and W/S on the right and left triggers. Press **Open test launcher** and start the game from that window. Compare a shallow press with a full press while moving the mouse. With the driving preset, test at low speed. Driving shares one axis for gas and brake, so you cannot hold both independently.
4. Return to **Fn + P + X** for Profile 2 or **Fn + P + Z** for Profile 1. This also gives you digital WASD again. Fully exit the game and launcher to discard the preset. Use the usual launcher for a normal session. Run one preset per session.

While the test dialog has focus, Relay reads the HE profile and WASD travel through the keyboard's configuration interface and the joystick position through Windows. The samples stay in memory and are discarded. Relay never writes keyboard profiles, installs drivers, patches a game, or edits bindings.ini. The [SDL mapping](https://wiki.libsdl.org/SDL3/SDL_HINT_GAMECONTROLLERCONFIG) is passed in the child process environment only. The current layout and SDL mapping were tested separately. In-game inheritance, movement curves, simultaneous mouse input and interaction with other controllers require a play test. If the game ignores the keyboard, try disconnecting other gamepads for the test.

## Downloads

Open **Downloads** from the sidebar or start Relay.exe with --downloads. Use **Add to list** to search your library by game or launcher. You can also choose **Add to install list** on an uninstalled title. Your list and its order are saved locally. The arrows move a game up or down. The × removes it from this list and leaves existing transfers alone.

**Install** requests one game. **Start next** requests the first eligible game in the visible list when Relay can send that request to its client. Check the launcher for confirmation, disk location, license requirements and download controls. A request can be declined. Relay never starts the following item automatically. Use **Refresh** after installation to update the Play button.

| Platform | What Relay can show and do |
| --- | --- |
| Steam | Request an install, read progress from local manifests, show recent game and Workshop completions, open [Steam Downloads](https://help.steampowered.com/en/faqs/view/71AB-698D-57EB-178C) or the [remote library](https://help.steampowered.com/en/faqs/view/1025-BD94-12FC-3409) |
| GOG Galaxy | Request an install, show available Galaxy jobs and byte counts, open Galaxy or the account page for offline installers |
| Epic Games | Open the Epic library and show incomplete installs when the launcher writes supported manifests |
| Ubisoft Connect | Request an install for recognized numeric game IDs, otherwise open Connect |
| Battle.net | Open the app and show recent progress when the local agent reports a recognized game's update |
| EA, Xbox and Minecraft | Open the launcher to choose and manage downloads |
| Microsoft Store | Open Downloads & updates |

Relay checks local records every three seconds while you view Downloads. Speed and time remaining are estimates from observed changes. Launcher records can lag, be missing, or omit running transfers. Pause, resume, cancel, bandwidth and scheduling for game transfers stay in the launcher. Missing clients have store links. A library record alone does not confirm a license or PC compatibility.

For supported files from the store browser, choose a new file name in **Save**. Relay never automatically runs the file. Pause, resume when available, cancel or open the completed file's folder in **Downloads**. You can leave the store during a transfer. Keep Relay running until it finishes. File history is limited to this session. Some store redirects, downloads and sign-ins require a regular browser.

## Trying a game without its launcher

1. Open **Launchers** and select **View** next to a platform. The counts describe the launch routes configured in Relay.
2. Open an installed game and select **Launch options**. Use **Use EXE** for a recognized game file or **Choose EXE** to browse. A suggested file is a candidate only. Only choose executables you trust.
3. Select **Launch directly** to bypass the shared Steam shortcut. When it is convenient, fully exit the original client and press **Play**. Check that the game reaches playable gameplay, that your saves are available and that the client stayed closed. Use **Mark tested** to record the result. The **Restore default** button returns to the platform launch method.
4. Keep any launcher needed for licensing, multiplayer, updates, saves or achievements. Steam games may start EA or Ubisoft Connect. Installation counts cannot rule out these dependencies.

**Back up game directories, saves and mods separately before any uninstall.** [Steam Support](https://help.steampowered.com/en/faqs/view/3c73-90f9-f600-0266) warns that uninstalling Steam can remove installed games. Relay does not uninstall anything.

GOG's [offline backup installers](https://support.gog.com/hc/en-us/articles/360003934757-How-to-download-the-backup-installers-or-bonus-content-for-my-GOG-games) work without Galaxy. Open **GOG → My purchases**, choose a game and use the backup installers. Scan again or assign its EXE. Without a client, online features and automatic updates may be unavailable.

## Library and social features

- **Steam** reads install manifests, the active or most recently used local profile, play history, artwork and achievement data. The Steam platform page offers an optional owned-games refresh. A record of past play does not prove permanent ownership. Games, demos, bonus content and software can all appear.
- **GOG Galaxy** supplies previously imported titles, artwork and available achievement data for GOG, Steam, EA, Epic, Ubisoft and Xbox. Relay skips DLC and hidden records during the Galaxy import. These are snapshots that can be incomplete or outdated. Without the Galaxy database, Relay retains its last import. Local refresh does not contact those accounts.
- **Epic Games** can also import owned application names and IDs from the local Windows launcher's library cache when a single account cache is present. It can include DLC, tools and betas. Existing play history and artwork are retained.
- **Windows, EA, Epic, Ubisoft, GOG and Battle.net** use supported local package, registry and manifest records. Xbox history can include console titles. Some installations, versions and paths are not detected. Add missing standalone games manually.
- **Minecraft** detects supported Windows launcher and Bedrock packages. A custom Java launcher can be added as a local game. Java worlds and advancement files are not imported.
- **Local games** can be added with **Add game**. Choose one or more Windows executables. Removing an entry leaves the original file in place.
- **Achievements** counts each platform list separately, including different versions of a game. ROM copies that share a RetroAchievements set count once. No records on a platform means there is no data to display. A game may have an incomplete list or a stale count. Hidden descriptions can be revealed where available.
- **Friends** starts with Steam's cached contacts, which may include former contacts. A profile link opens in your browser. Chat requests open Steam without sending a message. Other platform buttons open the respective clients. Each network keeps its own conversations. Relay has no shared chat inbox.
- **Stores** opens official storefronts in Relay. Start Relay.exe with --stores to go straight to this page.

## Shopping in Relay

Choose **Stores → Browse in Relay** or **Store page** on a game. The top bar shows the website domain. Use its dropdown to switch stores, the arrows to move through pages, and the shop icon to return to that store's home page. Store audio starts muted. Close the store with **×** to return to the search results or the game's details. Opening another section also closes the store.

Enter a title and press **Compare** or Enter to send the search to Steam and GOG for public US prices in USD. Clicking an offer opens the listing in Relay. Check the edition, region, final price and your account's ownership before buying. A library match can come from past play history.

**Search store** sends a title directly to Steam, GOG, Epic Games, Ubisoft, Xbox or the Microsoft Store. EA and Battle.net open their catalogs. Minecraft opens its PC edition page.

The store handles sign-in and payment. Some account providers, popups, payment redirects and downloads require a regular browser. Use **Open in browser** to open the last public store page. You may need to sign in or add items again, since your browser and Relay have separate sessions. Relay never places orders on your behalf. Use **Refresh** after installing a purchase, or use the available account sync for that platform.

The store viewer is created on demand in a separate WebView2 profile. It has no Relay message bridge, local library mappings or host objects. It allows approved HTTPS hosts for the selected store, requires a Save prompt for supported downloads, blocks external app links, and disables browser password saving and form autofill. Signed-in sessions and site data can persist after closing the view. To remove them, use **Settings & data → Clear store data**. This leaves your regular browser and Relay's local catalog alone.

## Emulator setup

Open **ROMs → Emulator setup** or **Add game → Emulator setup** for official downloads and a list of cores. Relay includes the Steam shortcut helper **Relay ROMs.exe**. Emulators, cores, game files and BIOS files are separate. You can skip this setup if you only play PC games.

### RetroArch

1. Install the Windows desktop build from [RetroArch](https://www.retroarch.com/platforms.html).
2. In RetroArch, choose **Online Updater → Core Downloader** and install the cores for the systems you play. Relay looks for them in the `cores` folder beside `retroarch.exe`. See the [official core guide](https://docs.libretro.com/guides/download-cores/) if the downloader is missing.
3. In Relay, choose **ROMs → Add ROMs**, select one or more files for the same emulator, then select `retroarch.exe` if prompted. Select **Play** to launch a game.

| System | RetroArch core | Files Relay recognizes |
| --- | --- | --- |
| Game Boy, Game Boy Color | Gambatte | `.gb`, `.gbc` |
| Game Boy Advance | mGBA | `.gba` |
| NES | FCEUmm | `.nes` |
| Super Nintendo | Snes9x | `.sfc`, `.smc` |
| Genesis, Master System, Game Gear | Genesis Plus GX | `.md`, `.gen`, `.bin`, `.sms`, `.gg` |
| Neo Geo Pocket, Neo Geo Pocket Color | Beetle NeoPop | `.ngp`, `.ngc` |
| Neo Geo | FinalBurn Neo | `.zip` inside a folder named `NEOGEO` |
| PlayStation | PCSX ReARMed | `.pbp` |

Relay treats a standalone `.bin` as a Genesis cartridge when you select RetroArch. For other systems or formats, use a compatible emulator that accepts the game path as its argument. Choose **All files** in the file picker if the extension is hidden.

### PlayStation 2

1. Get the Windows version of [PCSX2](https://pcsx2.net/downloads/). Run its [first-time setup](https://github.com/PCSX2/pcsx2/blob/master/pcsx2/Docs/Configuration_Guide/Configuration_Guide.md) with a BIOS from your own PS2. Set up your controller and memory cards in PCSX2.
2. In Relay, choose **ROMs → Add ROMs**, select a disc image such as an ISO or CHD and choose `pcsx2-qt.exe`. If **Add PS2 disc** is already available, it uses your configured copy of PCSX2.
3. Select **Play**. Press **Esc** for the PCSX2 pause menu.

## Playing ROMs

Choose **ROMs** and select a system or search for a title. Press the green Play button or open the cover and select a **Version** if several editions are available. Relay prefers the last edition you played. You can also find these titles in **Library**, where **PC only** hides them. Launching Relay.exe with the --roms argument opens this page directly.

- RetroArch uses its configured cores and save directories. Press **F1** for the menu and **Esc** to quit. On Neo Geo, use Select to insert a coin and Start to begin.
- **Add ROMs** links selected files in place. Supported cartridge images and PlayStation PBP files can use the configured RetroArch automatically. For other formats, choose an emulator that accepts a file path. Use **Launch options** to change the emulator. If you move a linked file, add it again from the new location.
- Relay loads missing cover images on demand from [Libretro thumbnails](https://github.com/libretro-thumbnails/libretro-thumbnails) on raw.githubusercontent.com. Requests include the public cover filename. Your local paths, game data and saves stay on your PC. Cached art remains available offline.

## Steam overlay for local games and ROMs

Native Steam games retain their own Steam entries. To use the overlay on compatible local executables, RetroArch and PCSX2, add one shortcut per account.

1. Leave **Relay ROMs.exe** next to **Relay.exe**. Choose **Settings → Steam overlay → Relay folder** in Relay.
2. Sign in to the Steam client. Under **Add a Game → Add a Non-Steam Game → Browse**, choose **Relay ROMs.exe**. Enable the overlay in Steam and shortcut properties. In the shortcut’s controller properties, choose your Steam Input setting. Refresh Relay.
3. Start a game with **Play** in Relay. Press **Shift+Tab** or your configured shortcut. Screenshots, recordings and controller layouts share the **Relay ROMs** entry. The helper allows one simultaneous session. It waits for Relay's local launch request and reports the actual process so F10 can follow an emulator.

Select **Launch options → Launch directly** to skip the shared route per game. **ROMs → Steam overlay** can disable the route for all ROMs. Direct launch is also used without the shared shortcut. Steam Input and the overlay depend on the client, controller, rendering API and game. Microsoft Store packages, URL handoffs and third-party clients may not pass them through. See [Steam's compatibility guidance](https://help.steampowered.com/en/faqs/view/33E8-5EDF-24E6-4CFB).

## ROM achievements

[RetroAchievements](https://retroachievements.org/) is a free service for supported games and emulators. Use **ROMs → RetroAchievements** in Relay to open setup.

1. **To earn unlocks**, sign in to RetroAchievements in [RetroArch](https://docs.libretro.com/guides/retroachievements/) under **Settings → Achievements**, enable achievements and restart the game. For PS2, sign in separately under **Settings → Achievements** in PCSX2. Leave Hardcore disabled if you use save states. Sign-in and game verification happen in the emulator.
2. **To see progress in Relay**, choose **Connect & sync**. Enter your username and the Web API key from the [Keys section](https://retroachievements.org/controlpanel.php). Relay keeps this key in memory for the session. The next time you open Relay, you can browse cached progress without a key. Enter the key again to sync.
3. Choose **With achievements** to filter the ROM library to matched versions. Use the **Achievements** tab of a game to load individual titles, requirements, badges, points and unlock dates. Select **Refresh set** after playing, or use **Sync progress** to update totals across the library. The main **Achievements** page counts each set once across ROM copies. Hardcore unlocks count toward the total once.

Relay checks each ROM locally against the [official system lists](https://api-docs.retroachievements.org/v1/get-game-list), cached for seven days. Genesis, SNES, GB, GBC, GBA, NES, Master System, Game Gear and Neo Geo Pocket use file identifiers. Neo Geo arcade uses the archive's short name. A supported set may require a particular revision, region or core. Some games have no set.

For PS1 and PS2 discs, open the game's **Achievements** tab and enter the number from its RetroAchievements game page. Manual links display the selected set without confirming the disc version. Choose **Unlink** to remove one.

Relay requests the console catalogs, profile, progress and selected game lists from RetroAchievements over HTTPS. It loads badges from media.retroachievements.org. Relay keeps the files, file identifiers and paths on this PC. Local data, including username, game links and progress, is stored in `rom-achievements.json.gz` and its backup. Switching accounts replaces displayed progress. RetroArch and PCSX2 manage their own sign-in and online services.

## Steam Families

Open **Steam → Sync family** with the Steam desktop app signed in. Use the Steam mobile app’s Steam Guard scanner to approve **Relay Game Library** for the same account. This is a separate SteamKit2 session. Relay requests family membership and games, then signs out. The QR challenge and sign-in credentials stay in memory. No Steam Web API key is needed for the family import.

Choose **Family** to show games shared by another family member, including games that have never been played on this PC. A game with your own copy and a family copy appears once. Choose **Borrowed** to see only shared games for which Steam listed no personal copy. Open a game to see the contributing members and number of copies. If Steam provided usage data, availability is shown as of the last sync. Steam decides whether a copy is available when you play. Install and launch use the Steam client.

Relay stores a snapshot of game IDs, titles, owner IDs, sync time and available usage data in the account-specific steam-family file under the local Relay data folder. The family list loads only for the active Steam account and matching family group. **Refresh** reads the saved list. Choose **Sync family** again after membership or library changes. Past play, local installs and Galaxy history may remain visible under **All** when access expires. Individual playtime and achievements come from your own Steam records.

## Signing in to other stores

Choose **Sign in** on the Epic Games, EA or Ubisoft platform page or in **Launchers**. The official account page opens in Relay's isolated storefront browser. Use **Open in browser** if a sign-in provider requires a regular browser. The launcher, your regular browser and Relay's storefront can have separate sessions. Website sign-in alone does not import a full game library. Open the launcher for installation or license checks. Refresh Relay to detect local installations and supported library caches.

## Optional Steam sync

Use **Steam → Sync owned**, **Friends → Load Steam friends** or a Steam game's **Achievements → Steam sync**. These use Valve's [Web API](https://partner.steamgames.com/doc/webapi_overview) with your own user key in a local Windows dialog. Keep the key private. Relay sends it to api.steampowered.com in a request header and keeps it in memory only for this session. Opening a Steam profile locally once is required to identify the account. Access depends on profile privacy and Valve's API availability. Friend status is a point-in-time response. No key is required for the local library.

## ROM artwork and instruction manuals

**While playing, press F10** to open the current ROM’s manual. Press **F10** again or select **Back to game** to resume at the game window. Reopening the reader during that session keeps the page, scroll position and zoom. The first download can take a moment. You can return to the game while it finishes.

Keep Relay running, even if minimized. The shortcut follows the foreground emulator launched by Relay for a game with a matched or linked PDF. The emulator must keep its own launch process and allow other windows to take focus. If another app has reserved F10, switch to Relay and choose **Read manual**. RetroArch on this PC pauses when it loses focus. For PCSX2 and other emulators, pause the game first if needed. Relay leaves emulator settings and controller bindings unchanged.

In **ROMs**, use **All media** to filter for **With manual**, **Missing manual** or **Missing artwork**. Open a game to see the source and language for its manual. Matches are shared by versions of a title on the same console. The scan may show another region or edition. Neo Geo MVS scans may include operator instructions.

**Read manual** opens a separate Relay window. Scroll with the **mouse wheel** to read continuously across pages. Hold **Ctrl** and scroll to zoom around the pointer, or hold **Shift** and scroll to pan sideways. Use Left and Right or Page Up and Page Down to turn pages, + and − to zoom, **Fit width** for small text, and Esc to close. The first open fetches one PDF and checks its size and CRC before caching it. **Offline copy** indicates a local download. **Add PDF** or the + button links an existing PDF. The × beside a linked manual removes the link and restores the archive match when available. Keep linked files in place.

Relay uses the [RetroKit manual index](https://retrokit.dev/manuals), including its compressed [Internet Archive collection](https://archive.org/details/retrokit-manuals), individual archive collections such as [Kirkland’s Game Boy Advance scans](https://archive.org/details/kirklands-manual-labor-nintendo-game-boy-advance-usa-4k-version), and the [Game Boy Manual List](https://www.kleemans.ch/static/gb-manuals/). Requests send a public document name to the hosting site. Availability can change.

Some games without box art use [Libretro title screens](https://github.com/libretro-thumbnails/libretro-thumbnails) or frames captured from the local cartridge image. Check the caption above the game title. **Library label** marks a title with no matching image. Use **Launch options → Change cover** for your own artwork.

## Data and recovery

The gear by the profile opens **Settings & data**. **Open data folder** opens %LOCALAPPDATA%\RelayLibrary. Relay does not modify launcher databases. Catalog records, cached contacts, achievement details and artwork are personal data. Keep the folder private.

Close Relay before copying data. Back up catalog.json.gz, rom-library.json, preferences.json if present and the art folder together. Back up your ROMs and emulator folders separately. To restore, close Relay and copy a known good backup over the corresponding file. Keep your current files elsewhere first. On startup Relay rescans available sources and retains missing catalog entries, with their install status rechecked. Unsupported, hidden or removed titles can linger in prior snapshots.

Include `rom-media.json`, the `manuals` folder and your separately linked PDF files in backups. `ROM media report.csv` records import-time matches and gaps. Local links and cover overrides are saved in preferences.

Achievement screens can load icons from Steam and GOG. Online store search loads product images. No web server, scheduled task, startup item or background synchronization service is required.

## Development

Publishing Relay.csproj also publishes the companion **Relay ROMs.exe**. Ship both files together. To check overlay support, run the copy of Relay.exe installed beside the helper registered in Steam with `--test-ui --test-rom-overlay --short`. Add `--fullscreen` for the fullscreen path. This opt-in check runs the local Super Mario World SNES ROM with isolated saves for about eight seconds, verifies the emulator handoff, F10 watcher and Steam renderer, then exits. Steam's existing recording settings apply. Without `--short` the check allows about 90 seconds to try Shift+Tab manually.

Build from source on Windows with the .NET 10 SDK and WebView2. For a self-contained Windows installer, run **installer\build.ps1** using PowerShell 7 with NSIS 3.13 on PATH, or supply **-Compiler** with the path to makensis.exe. The build script checks the Microsoft signature on the WebView2 bootstrapper and gathers the runtime notices. A regular framework-dependent publish requires the .NET 10 desktop runtime.

```powershell
dotnet restore
dotnet publish -c Release -o dist
dotnet run -c Release -- --audit
dotnet run -c Release -- --test-ui
dotnet run -c Release -- --test-stores
dotnet run -c Release -- --test-stores --searches
```

Close the running instance before the audit, which creates a local inventory in artifacts. The UI smoke test targets this PC's library and includes installed Cyberpunk 2077, a Steam and GOG catalog lookup, ROM filters, launch plans and screenshots. It builds launch and install commands without executing them. Download checks use an in-memory install list, isolated launcher fixtures and a temporary loopback server to exercise WebView2 pause, resume, completion and cancellation with a 1 MiB test file. Store checks use a private test profile and visit public pages without signing in or buying anything. Run one diagnostic at a time. The artifacts folder is private and excluded from source control.

The Windows app package excludes game images, BIOS files, emulators, personal settings and the catalog. The local import uses tools/prepare-roms.py for this PC's specific Miyoo backup and mounted Drive archive, tools/boxindex.py for public cover names, and tools/build-rom-catalog.py to rebuild rom-library.json from the import inventory, RetroArch databases and optional cover names. These one-time scripts require Python and msgpack for the catalog. They are separate from the in-app refresh.

The optional media import uses Python and Pillow. From the project directory, `tools/index_rom_media.py` caches public metadata, `tools/fetch_rom_art.py` retrieves matching Libretro images, and `tools/build_rom_media.py` stages an overlay and CSV in `artifacts/media/stage`. The build can reuse locally reviewed frame selections in `artifacts/media/frames.json` and supplemental Game Boy records in `gb-extra.json`. The separate `tools/capture_rom_art.py` uses the installed cores and local ROMs to produce candidate screenshots. Check screenshots before selecting them. Back up the current overlay before copying staged data into the private RelayLibrary data directory. Keep media and reports out of the application package. For the local collection, `--test-ui --test-manuals` also exercises sample downloads, offline reopening and the reader.

Source files separate local import, launch planning, Web API access, store search and the embedded WebView2 interface. The included icon assets and notices are listed in THIRD-PARTY.txt.

The separate `--test-ui --test-game-manual` integration check runs the local Super Mario World cartridge in a windowed RetroArch process with isolated saves under `artifacts/game-manual-run`. This opt-in test temporarily moves focus and sends F10 while its own session is active. It checks the PDF reader, return to play, page and zoom retention, and cleanup on exit. It requires the local SNES collection and a free F10 shortcut.



