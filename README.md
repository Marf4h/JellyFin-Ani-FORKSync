[![Issues](https://img.shields.io/github/issues/Marf4h/JellyFin-Ani-FORKSync.svg?style=flat-square&logo=github&logoColor=white)](https://github.com/Marf4h/JellyFin-Ani-FORKSync/issues)

# JellyFin-Ani-FORKSync

**JellyFin-Ani-FORKSync** is a Fork of <a href="https://github.com/vosmiic/jellyfin-ani-sync">**Ani-Sync Jellyfin Plugin**</a> that consists of changes and features that I want to add on my own. That is mostly born out of IMDb/TMDb merging all seasons of shows like JJK into Season 1 :sob:

BUT WHATEVER IDC THIS IS MY FORK MWAHAHA


But let me be fr rn this plugin is <u>GOATED</u>


## What are the changes from the original Ani-Sync?

#### New-Feature :

Added **Manual Episode Range Overrides** inside the plugin config page so you can map specific Jellyfin episode ranges directly to the right season/entry (including open-ended ranges for still-airing shows where the `.mkv` isn't even on your drive yet).

- Supports all 6 Ani-Sync providers (**MyAnimeList**, **AniList**, **Kitsu**, **Annict**, **Shikimori**, and **Simkl**) with multi-select toggles and mandatory ID inputs for each provider you enable.
- Checked before `anime-list-full.xml` and the ARM server so weird/merged season numbering doesn't break tracking.

#### New-Feature (Optional) :

Added a **Series-Page Shortcut Button** (via [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)) right next to Play / Played / Favorite on an anime's main page that jumps straight to the Episode Overrides UI pre-filled with that show.

- Includes an HTML-only guard so it won't inject into JS chunks and break the web video player.

## Changes & Modification Dates (GPLv3 §5(a))

- `2026-12-29`: Added Manual Episode Range Overrides & optional Series-Page Shortcut Button (`v4.7.0.1`, commit `0a0e42a`).
- `2026-12-29`: Added configurable AniList final-episode Watching option `anilistKeepFinalEpisodeWatching` (`v4.7.0.2`, commit `dfb2c15`).
- `2026-12-29`: License/compliance cleanup (removed unused `System.Collections 4.3.0`, removed tracked third-party DLLs from `bin-release/`, added modification notices, updated metadata, included `LICENSE.md` in releases) (`v4.7.0.3`).

## Installation / Build

- **Plugin Repository URL (Automatic):** `https://raw.githubusercontent.com/Marf4h/JellyFin-Ani-FORKSync/master/manifest.json`
  - Note: `beta-manifest.json` and `unstable-manifest.json` in this repository remain upstream `vosmiic` references and are not used for fork releases.
- **Building from Source:** Requires **.NET 10** (`net10.0`). Build with `dotnet publish --configuration Release` inside `jellyfin-ani-sync/`.

## External Tools

- **Series-Page Shortcut Injection (Optional):** [IAmParadox27/jellyfin-plugin-file-transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)
- **Anime Lists:** Uses XML mappings from [Anime-Lists/anime-lists](https://github.com/Anime-Lists/anime-lists) (and [Fribb/anime-lists](https://github.com/Fribb/anime-lists) via arm-server) to match watched shows across providers.
- **Anime Offline Database / ARM Server:** Uses the API from [BeeeQueue/arm-server](https://github.com/BeeeQueue/arm-server) backed by [~~manami-project/anime-offline-database~~](https://github.com/manami-project/anime-offline-database) / [cedya77/anime-offline-database](https://github.com/cedya77/anime-offline-database) to cross-reference provider IDs.

## Support the Original Creators

The original Github [Repo](https://github.com/vosmiic/jellyfin-ani-sync)

Got feature ideas or bugs for the upstream plugin? Open a [Discussion](https://github.com/vosmiic/jellyfin-ani-sync/discussions/new/choose) on the original repo.

Check out the upstream [Wiki](https://github.com/vosmiic/jellyfin-ani-sync/wiki) for setup instructions.

## License

This project is licensed under **GPL-3.0-only** — see [LICENSE.md](./LICENSE.md) for the full license text.

This program is distributed in the hope that it will be useful, but **WITHOUT ANY WARRANTY**; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.

Upstream work is Copyright (c) the original contributors of [vosmiic/jellyfin-ani-sync](https://github.com/vosmiic/jellyfin-ani-sync). This repository hosts the Corresponding Source for all **JellyFin-Ani-FORKSync** fork releases.
