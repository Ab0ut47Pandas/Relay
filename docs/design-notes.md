# Relay 0.11 design notes

## What players asked for

These are examples of specific requests, not a representative survey. I prioritized ideas that help with a large mixed library and can run locally without new account access.

| Player problem | Decision in 0.11 | How to try it |
| --- | --- | --- |
| [Combining filters in Playnite](https://www.reddit.com/r/playnite/comments/17ansge) takes too many preset combinations. | Combine filters independently. Save the current search and sort with any combination. | Choose PC only, Installed, Favorites and a collection. Save the view. |
| [Backlog tracking and choosing what to play](https://www.reddit.com/r/playnite/comments/1h6r0hr) compete with keeping a simple launcher. | A game can have one status and several collections. Random selection uses only installed games from the current results. | Mark games as Backlog, filter by that status, then choose Pick for me. |
| [Heroic issue 3010](https://github.com/Heroic-Games-Launcher/HeroicGamesLauncher/issues/3010) describes duplicates and the need to keep access to individual stores. | Choose a preferred copy within an existing group. Keep other copies, achievements and launch routes accessible. | Filter for Multiple copies. Open Organize and choose an edition. Manual merging of unrelated entries remains a future option. |
| Installing a launcher should take very little setup. | Ship [self-contained .NET binaries](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) with a per-user installer. Check for [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution) before running the Microsoft bootstrapper. | Open Quick setup and check which platforms were found. Build an install list in Library. Each store retains its own confirmation step. |

## Discord ideas for later

No Discord SDK, connection, activity sharing or account linking ships in this build.

**First choice — a game night shortlist.** Select two to five games from a saved collection and preview a neat poll with title, platform and an optional official store link. Only the chosen entries leave the PC when the user explicitly shares. Avoid exposing family lenders, file paths, play history and unselected titles. Start with copy-to-clipboard sharing so no bot or server permission is required. Later a user-installed Discord app could tally votes. Each player would see a local Play or Install action for the winner using their own preferred copy.

**Optional Rich Presence.** Start with a local preview and default to off. Offer separate controls for PC games, ROMs and specific titles. A generic “Playing a retro game” mode could hide the title. Suppress hidden entries and let users pause sharing instantly. Share only after confirming the actual game is running and clear on exit. Avoid claiming a game is running when only its launcher opened. Leave existing native game presence alone whenever possible. [Discord's Rich Presence guide](https://docs.discord.com/developers/discord-social-sdk/development-guides/setting-rich-presence) describes desktop RPC and optional links.

**Later — invitations.** Support invitations only for titles with a documented join flow. A safe fallback is a game details card. Treat all incoming data as untrusted. A friend can suggest a title but must never be able to run an executable, command or arbitrary URL on someone else's computer. Match a known platform identifier locally and require confirmation before opening the game.

## Compatibility boundary

Steam's one shared shortcut gives suitable local programs an overlay and a common controller profile. Individual mappings would require individual Steam entries. Microsoft Store packages, launchers that restart via a service and games that block overlays can require their own route. [Valve describes compatibility limits for non-Steam software](https://help.steampowered.com/en/faqs/view/33E8-5EDF-24E6-4CFB).
